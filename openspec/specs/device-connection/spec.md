# device-connection Specification

## Purpose

How every Patchbay protocol client opens, uses, heals and closes its connection to a device, so all libraries in the family behave the same and protocol packages contain only protocol logic.

## Requirements

### Requirement: Channel API
A connection SHALL expose a writer for commands and a reader for events. Commands SHALL be sent to the device in the order they were written; decoded events SHALL be readable in the order they were received. Opening a connection SHALL return immediately and connect in the background.

#### Scenario: Command and event
- **WHEN** a command is written and the device answers
- **THEN** the command's bytes reach the device and the decoded answer can be read from the events reader

#### Scenario: Non-blocking open
- **WHEN** a connection is opened to a device that is slow to accept
- **THEN** the open call returns at once and commands written meanwhile are sent after the connection is established

### Requirement: Connection state
A connection SHALL expose its current state (connecting, connected, reconnecting, closed) and a way to observe state changes and to await the connected state with a cancellation token.

#### Scenario: State sequence
- **WHEN** a connection is opened, the device drops it and the device comes back
- **THEN** the observed states are connecting, connected, reconnecting, connected

#### Scenario: Await connected
- **WHEN** a caller awaits the connected state and the device accepts the connection
- **THEN** the wait completes; when the caller's token is cancelled first, the wait is cancelled instead

### Requirement: Automatic reconnect
A connection SHALL reconnect after an unplanned connection loss, waiting with exponential backoff between attempts. Reconnect behaviour SHALL be configurable per connection (delays, attempt limit, whether commands written while disconnected are sent after reconnecting or dropped). By default it SHALL retry without limit and send held commands after reconnecting. When an attempt limit is reached, the connection SHALL move to closed and complete the events reader with the error.

#### Scenario: Device restarts
- **WHEN** a connected device restarts and is reachable again after a few seconds
- **THEN** the connection returns to connected without any action by the caller, and commands written during the outage are sent in order

#### Scenario: Giving up
- **WHEN** the attempt limit is 3 and the device stays unreachable
- **THEN** after three attempts the state is closed and reading events ends with an error that names the endpoint

### Requirement: Commands after connect
A protocol SHALL be able to declare commands that are sent automatically after every successful connect and reconnect, before any command held from the caller.

#### Scenario: Re-sync after reconnect
- **WHEN** a protocol declares a status query as a connect command and the connection is re-established
- **THEN** the status query is sent first and its answer appears on the events reader

### Requirement: Protocol plug-in points
A protocol SHALL be able to plug in either as a byte codec (commands to bytes, bytes to events, with framing) or as a stage that also receives connect and disconnect notifications and may hold back commands until it is ready. Both kinds SHALL get the same channel API, state, reconnect and disposal behaviour.

#### Scenario: Handshake before commands
- **WHEN** a lifecycle-aware protocol must complete a handshake after connecting
- **THEN** caller commands are held until the protocol reports ready, and the handshake runs again after each reconnect

### Requirement: Disposal
Disposing a connection SHALL stop reconnecting, close the socket, complete the events reader without error, move the state to closed and release all actors and streams it created. Writing a command after disposal SHALL fail.

#### Scenario: Dispose while reconnecting
- **WHEN** a connection is disposed while it waits for the next reconnect attempt
- **THEN** no further attempt is made, the state is closed and the events reader completes

### Requirement: Testable without a device
A connection SHALL accept a replacement transport, so a protocol's tests can run it against an in-memory peer that accepts, refuses or drops the connection and exchanges bytes, without opening sockets. The published package SHALL NOT contain test helpers.

#### Scenario: Protocol test
- **WHEN** a protocol test writes a command through a connection backed by the in-memory peer
- **THEN** the test observes the encoded bytes at the peer and can push a reply that appears as a decoded event
