# home-connect-client Specification

## Purpose

Defines how a Patchbay Home Connect client talks to the Home Connect cloud API from Akka.NET: building it on an existing `ActorSystem`, sending commands, receiving responses and live appliance events over channels, staying subscribed through outages, and obtaining OAuth access tokens.

## Requirements

### Requirement: Client runs on an existing ActorSystem
The library SHALL build a Home Connect client on an `ActorSystem` supplied by the caller, against either the production API or the Home Connect simulator, and SHALL NOT create an `ActorSystem` of its own.

#### Scenario: Client against the simulator
- **WHEN** a user builds a client for the simulator with an access token on their `ActorSystem`
- **THEN** the client sends its requests to the simulator's base address, and no additional `ActorSystem` exists

#### Scenario: Disposing the client
- **WHEN** the user disposes the client
- **THEN** its streams stop, its command channel no longer accepts commands, and the caller's `ActorSystem` keeps running

### Requirement: Commands in, messages out over channels
The client SHALL accept commands through a `ChannelWriter` and SHALL deliver every response and event that is not awaited by a request through one `ChannelReader`.

#### Scenario: Fire-and-forget command
- **WHEN** a user writes a command that changes a setting and does not await it
- **THEN** the typed response for that command appears on the client's message channel

#### Scenario: Bounded command input
- **WHEN** the command channel is full
- **THEN** a non-waiting send reports failure and an awaiting send waits until there is room

### Requirement: Awaiting a typed response
The client SHALL let a caller send a request command and await its typed response. An awaited response SHALL NOT also appear on the message channel.

#### Scenario: Successful request
- **WHEN** a user awaits a request for the list of appliances
- **THEN** the call returns the typed appliance list, and that response is not delivered on the message channel

#### Scenario: API error
- **WHEN** the Home Connect API answers a request with an error status
- **THEN** the awaited call fails with an error that carries the HTTP status, the API's error key and the request's correlation ID

### Requirement: Live appliance events
The client SHALL subscribe to the Home Connect event stream for all appliances on the account or for one appliance, and SHALL deliver each received event as a typed message on the message channel.

#### Scenario: Status change while subscribed
- **WHEN** the user is subscribed and an appliance reports a status change
- **THEN** a message naming the appliance and the changed keys and values appears on the message channel

#### Scenario: Subscription scoped to one appliance
- **WHEN** the user subscribes for one appliance ID
- **THEN** only events for that appliance are delivered by that subscription

### Requirement: Event stream survives disconnects
When the event stream drops, the client SHALL report the disconnect on the message channel and SHALL resubscribe with backoff, without the user resubscribing.

#### Scenario: Network outage
- **WHEN** the event stream connection is lost and the network returns later
- **THEN** a disconnect message with the reason appears on the message channel, and events flow again after the client resubscribes on its own

#### Scenario: Fresh token on resubscribe
- **WHEN** the client resubscribes after a disconnect
- **THEN** it asks the token source for a current access token instead of reusing the one from the first subscription

### Requirement: Access token source
The client SHALL obtain the bearer token from a caller-supplied token source for every request and every (re)subscribe, so the caller controls refresh.

#### Scenario: Token refreshed by the caller
- **WHEN** the caller's token source returns a new token after the old one expired
- **THEN** the next request uses the new token

### Requirement: Built-in authorization code flow
The library SHALL provide an OAuth authorization code flow for Home Connect that exchanges the authorization code for tokens, persists them in a caller-chosen store, and refreshes the access token when it expires.

#### Scenario: First run
- **WHEN** no token is stored and the user starts interactive authorization
- **THEN** the flow gives the user the authorization URL, receives the callback, exchanges the code, and saves the tokens in the store

#### Scenario: Later run
- **WHEN** a refresh token is stored
- **THEN** the flow returns an access token without user interaction

#### Scenario: Persisted on disk
- **WHEN** the user picks the file-based token store
- **THEN** the tokens survive a process restart

#### Scenario: Refresh token rejected
- **WHEN** the token endpoint rejects the stored refresh token as expired or revoked
- **THEN** the flow fails with a typed OAuth error that carries the OAuth error code and HTTP status and states that the user has to authorize again

#### Scenario: Transient token endpoint failure
- **WHEN** the token endpoint answers a refresh with a rate limit or server error
- **THEN** the flow fails with a typed OAuth error that states that authorizing again is not required

### Requirement: OAuth callback without ASP.NET Core
The core package SHALL receive the OAuth callback without ASP.NET Core, either with its own local listener or through a caller-supplied callback receiver.

#### Scenario: Console app
- **WHEN** a console app without ASP.NET Core runs the authorization flow with default settings
- **THEN** the flow receives the callback on its own local listener at the redirect URI

#### Scenario: Custom receiver
- **WHEN** the caller supplies a callback receiver
- **THEN** the flow uses it and does not open its own listener

### Requirement: OAuth callback in an ASP.NET Core app
The ASP.NET Core integration package SHALL map the OAuth callback as an endpoint of the app and SHALL provide it to the flow as its callback receiver.

#### Scenario: Blazor app behind a reverse proxy
- **WHEN** an ASP.NET Core app maps the callback endpoint and passes the resulting receiver to the flow
- **THEN** the redirect from Home Connect is handled by the app's own endpoint and the flow completes
