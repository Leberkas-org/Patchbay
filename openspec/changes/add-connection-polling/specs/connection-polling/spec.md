# Spec Delta

## Purpose

Lets a caller read a device that does not push its state by calling a request/response method on a fixed interval, with behaviour tied to the connection's state, so every Patchbay library polls the same way.

## ADDED Requirements

### Requirement: Periodic call with its own results
A caller SHALL be able to start a poll on a connection with an interval and an async call. The poll SHALL run the call on that interval and deliver each outcome, in order, on a results reader that belongs to that poll alone. Several polls on one connection SHALL run independently.

#### Scenario: Two tiers
- **WHEN** one poll runs every 2 seconds and another every 10 seconds on the same connected device
- **THEN** each poll's reader receives only the results of its own call, at its own rate

### Requirement: Poll only while connected
A poll SHALL NOT run its call while the connection is not connected. Ticks that fall into a disconnected period SHALL be dropped, not queued, so no backlog of calls is sent after reconnecting.

#### Scenario: Outage
- **WHEN** a 2-second poll's connection is down for 30 seconds and then reconnects
- **THEN** no call is made during the outage and exactly one call is made right after reconnecting, not fifteen

### Requirement: Poll right after connecting
A poll SHALL make its first call as soon as the connection is connected, both when the poll starts on a connected connection and after every reconnect, then continue on its interval.

#### Scenario: Started before the connection is up
- **WHEN** a poll is started while the connection is still connecting
- **THEN** its first call is made as soon as the connection is connected

### Requirement: No overlapping calls
A poll SHALL NOT start a call while its previous call is still running. A tick that comes due during a running call SHALL be skipped.

#### Scenario: Slow device
- **WHEN** a 2-second poll's call takes 5 seconds to complete
- **THEN** only one call is in flight at any time and the next call starts at the first tick after it completed

### Requirement: Failures are reported
A call that fails SHALL deliver its error on the poll's results reader as a failed result, and the poll SHALL keep running. A failed call SHALL NOT end the poll or the connection.

#### Scenario: Timeout on one call
- **WHEN** one call of a running poll times out and the next one succeeds
- **THEN** the reader receives a failed result carrying the timeout, followed by a successful result

### Requirement: Stop at any time
Stopping a poll SHALL cancel its running call, make no further calls and complete its results reader without error. Stopping a poll SHALL NOT affect the connection or other polls. When the connection is disposed, its polls SHALL stop and their readers SHALL complete.

#### Scenario: Last viewer leaves
- **WHEN** a caller stops a poll while the connection stays open
- **THEN** that poll makes no more calls, its reader completes, and other polls on the connection keep running

### Requirement: A slow reader does not hold back the device
When a poll's results are not read, the poll SHALL keep the most recent results and drop older ones, so an unread poll never blocks the connection or other polls.

#### Scenario: Nobody reads
- **WHEN** a poll runs for an hour and nobody reads its results
- **THEN** the poll keeps calling, and a reader that starts reading finds only the most recent results, in the order they were made
