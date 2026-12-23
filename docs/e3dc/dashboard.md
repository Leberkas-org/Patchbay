# Dashboard

The repository ships a web dashboard for an E3DC, built on `Patchbay.E3dc`. It shows live power flows, history, every polled tag, and lets you send your own RSCP requests.

![Dashboard](./images/docs-01-dashboard-top.png)

## Run it with Docker

Every `Patchbay.E3dc` release publishes the dashboard as `ghcr.io/leberkas-org/e3dc-dashboard`:

```shell
docker run -p 8080:8080 \
  -e E3DC__Host=192.168.1.100 \
  -e E3DC__User=you@example.com \
  -e E3DC__Password=your-portal-password \
  -e E3DC__RscpKey=the-key-set-on-the-device \
  ghcr.io/leberkas-org/e3dc-dashboard
```

Then open `http://localhost:8080`.

## Run it from source

```shell
dotnet run --project samples/Patchbay.E3dc.Dashboard
```

Put the connection settings into `samples/Patchbay.E3dc.Dashboard/appsettings.json` under `E3DC`, or pass them as environment variables like above.

## Settings

| Setting | Default | Meaning |
|---|---|---|
| `Host` | `192.168.1.100` | Address of the E3DC. |
| `Port` | `5033` | RSCP port. |
| `User`, `Password` | empty | Your E3DC portal login. |
| `RscpKey` | empty | The RSCP key set on the device. |
| `FastPollingIntervalSeconds` | `2` | Interval of the power flow poll. |
| `MediumPollingIntervalSeconds` | `10` | Interval of the detail poll, which runs only while a browser is open. |
| `HistoryRetentionMinutes` | `60` | How much live history the chart keeps. |
| `BatDeviceIndex`, `PviDeviceIndex`, `PmDeviceIndex`, `DcdcDeviceIndex`, `WbDeviceIndex` | `0`, `0`, `6`, `0`, `0` | Device indexes to read. |

## Tabs

- **Dashboard**: energy flow, power chart and status panels for battery, inverter, power meter, DCDC converter, emergency power and wallbox.
- **History**: the values the device stores, per day, week, month or year.
- **Explorer**: every polled tag with its current value.
- **Request builder**: compose any RSCP request and see the raw answer.

![History](./images/docs-03-history.png)
