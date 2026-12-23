# Spec Delta

## Purpose

Lets an Akka.NET application read and control an E3DC S10 home battery over its local RSCP interface, with the connection, reconnect and polling behaviour shared by every Patchbay library.

## ADDED Requirements

### Requirement: Encrypted RSCP connection
The client SHALL connect to an E3DC over TCP (port 5033 by default) and exchange RSCP frames encrypted with the device's RSCP key. Every connection, including each reconnect, SHALL start with a fresh encryption state, so a reconnect never continues a previous connection's cipher state.

#### Scenario: Reconnect after a device restart
- **WHEN** the device restarts during a connection and the client reconnects
- **THEN** frames on the new connection decrypt correctly without any action by the caller

### Requirement: Frame validation
The client SHALL reject a received frame whose magic value or CRC32 checksum is wrong. Over TCP this only happens when the RSCP key does not match, so the connection SHALL close with an error that names the RSCP key and SHALL NOT keep retrying.

#### Scenario: Wrong RSCP key
- **WHEN** the configured RSCP key does not match the device's
- **THEN** no decoded data is delivered, the connection closes with an error naming the RSCP key, and no further connection attempts are made

### Requirement: Late answers
When the device does not answer a frame within the reply timeout, the client SHALL send the next request and SHALL discard the late answer when it arrives, so it is never taken as the answer to a later request. The connection SHALL stay open.

#### Scenario: Slow answer
- **WHEN** the answer to one request comes after its reply timeout, just before the answer to the next request
- **THEN** the next request completes with its own answer and the late one is dropped

### Requirement: Authentication on every connect
The client SHALL authenticate with the configured user and password after every connect and reconnect, before any caller request is sent. When the device rejects the credentials, the connection SHALL close with an authentication error and SHALL NOT keep retrying.

#### Scenario: Requests held until authenticated
- **WHEN** a caller sends a request while the client is still connecting
- **THEN** the request reaches the device only after authentication succeeded

#### Scenario: Wrong password
- **WHEN** the device answers the authentication with access level 0
- **THEN** the connection closes, the error names the authentication failure, and no further connection attempts are made

### Requirement: Request and response
The client SHALL offer awaitable requests that read tags, write a tag, or send raw RSCP items, and complete with the device's answer to that request. A request SHALL honour a timeout and a cancellation token, and pending requests SHALL fail at once when the connection is lost.

#### Scenario: Read power values
- **WHEN** a caller requests the PV, battery, grid and home power tags
- **THEN** the call completes with a response containing those tags and their values

#### Scenario: Error answer
- **WHEN** the device answers a requested tag with an RSCP error item
- **THEN** the response carries that error for the tag and the connection stays open

### Requirement: Connect-time reads
A caller SHALL be able to configure requests that are sent after every connect and reconnect, once authenticated. Their answers SHALL be delivered to the caller like any unsolicited response.

#### Scenario: Firmware update
- **WHEN** device info is configured as a connect-time read and the device reboots after a firmware update
- **THEN** after reconnecting the caller receives the device info with the new firmware version

### Requirement: Request builder and tag catalog
The client SHALL provide typed descriptors for the RSCP namespaces EMS, BAT, PVI, PM, DCDC, EP, WB, DB, INFO, HA, UM and SYS, and a fluent builder that combines reads of several tags and of indexed sub-devices into one request.

#### Scenario: Several devices in one request
- **WHEN** a caller builds one request reading battery 0, inverter 0 and power meter 6
- **THEN** a single RSCP frame is sent and the response holds each device's values

### Requirement: Typed snapshots
The client SHALL convert responses into typed snapshots for EMS power, battery, inverter, power meter, DCDC converter, emergency power, wallbox and device info. A conversion SHALL return nothing when the response lacks the tags it needs.

#### Scenario: Battery snapshot
- **WHEN** a response containing the battery tags is converted to a battery snapshot
- **THEN** the snapshot holds state of charge, voltage, current and charge cycles with their units applied

### Requirement: Polling
The client SHALL let a caller poll a request on an interval with the behaviour of the `connection-polling` capability, delivering each answer on that poll's own reader.

#### Scenario: Fast tier
- **WHEN** a caller polls the EMS power request every 2 seconds
- **THEN** a response arrives on the poll's reader about every 2 seconds while connected, and none are sent while disconnected

### Requirement: Testable without a device
The client SHALL accept an in-memory transport, so its tests can run encryption, authentication and request/response against a simulated E3DC without a network.

#### Scenario: Simulated device
- **WHEN** a test connects the client to an in-memory peer that speaks encrypted RSCP
- **THEN** the test can authenticate, answer a request and observe the decoded response
