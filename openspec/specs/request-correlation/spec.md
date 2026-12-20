# request-correlation Specification

## Purpose

Lets a Patchbay protocol offer awaitable request/response calls on top of its event stream, so protocols with replies (Modbus, Midea) share one tested implementation.

## Requirements

### Requirement: Await the matching reply
A protocol SHALL be able to define how to read a correlation key from a request and from an event. Sending a request SHALL return a task that completes with the first event whose key matches. Events that match no pending request SHALL still appear on the events reader.

#### Scenario: Out-of-order replies
- **WHEN** requests with keys 1 and 2 are sent and the replies arrive as 2 then 1
- **THEN** each task completes with its own reply

#### Scenario: Unsolicited event
- **WHEN** an event arrives whose key matches no pending request
- **THEN** it is delivered on the events reader and no request task completes

### Requirement: Timeouts and cancellation
Each request SHALL have a timeout (a configurable default, overridable per call) and SHALL honour a cancellation token. A timed-out or cancelled request SHALL be removed so a late reply is treated as unsolicited.

#### Scenario: No reply
- **WHEN** a request gets no reply within its timeout
- **THEN** its task fails with a timeout error that names the request

#### Scenario: Late reply
- **WHEN** a reply arrives after its request timed out
- **THEN** it is delivered on the events reader as unsolicited

### Requirement: Connection loss fails pending requests
When the connection is lost, pending requests SHALL fail with a connection-lost error rather than wait for their timeout. Requests sent while reconnecting SHALL follow the connection's policy for held commands.

#### Scenario: Drop during request
- **WHEN** the connection drops while two requests are pending
- **THEN** both tasks fail with a connection-lost error immediately

### Requirement: Key generation
The helper SHALL offer a thread-safe sequence for protocols that assign their own keys, wrapping at a protocol-defined maximum and skipping keys still pending.

#### Scenario: Wrap-around
- **WHEN** a 16-bit sequence reaches 65535 and key 0 is still pending
- **THEN** the next key handed out is 1
