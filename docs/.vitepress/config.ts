import { defineConfig } from 'vitepress'
import { withLikeC4 } from '@leberkas-org/vitepress-likec4'

export default withLikeC4({ likec4: { source: './modbus/likec4' } }, defineConfig({
  title: 'Patchbay',
  description: 'Akka.Streams-based protocol clients for Akka.NET',
  base: '/Patchbay/',
  appearance: 'dark',
  head: [['link', { rel: 'icon', type: 'image/svg+xml', href: '/Patchbay/icon.svg' }]],
  themeConfig: {
    logo: { light: '/logo.svg', dark: '/logo-dark.svg', alt: 'Patchbay' },
    siteTitle: false,
    nav: [
      { text: 'Guide', link: '/guide/connections', activeMatch: '^/guide/' },
      { text: 'E3dc', link: '/e3dc/', activeMatch: '^/e3dc/' },
      { text: 'Eiscp', link: '/eiscp/', activeMatch: '^/eiscp/' },
      { text: 'Modbus', link: '/modbus/', activeMatch: '^/modbus/' },
      { text: 'Midea', link: '/midea/', activeMatch: '^/midea/' },
      { text: 'HomeConnect', link: '/homeconnect/', activeMatch: '^/homeconnect/' },
      {
        text: 'NuGet',
        items: [
          { text: 'Patchbay', link: 'https://www.nuget.org/packages/Patchbay' },
          { text: 'Patchbay.E3dc', link: 'https://www.nuget.org/packages/Patchbay.E3dc' },
          { text: 'Patchbay.Eiscp', link: 'https://www.nuget.org/packages/Patchbay.Eiscp' },
          { text: 'Patchbay.Modbus', link: 'https://www.nuget.org/packages/Patchbay.Modbus' },
          { text: 'Patchbay.Midea', link: 'https://www.nuget.org/packages/Patchbay.Midea' },
          { text: 'Patchbay.HomeConnect', link: 'https://www.nuget.org/packages/Patchbay.HomeConnect' },
          { text: 'Patchbay.HomeConnect.AspNetCore', link: 'https://www.nuget.org/packages/Patchbay.HomeConnect.AspNetCore' },
        ],
      },
    ],
    sidebar: {
      '/guide/': [
        {
          text: 'Patchbay',
          items: [
            { text: 'Connections', link: '/guide/connections' },
            { text: 'Polling', link: '/guide/polling' },
            { text: 'Building a protocol', link: '/guide/building-a-protocol' },
          ],
        },
      ],
      '/e3dc/': [
        {
          text: 'Guide',
          items: [
            { text: 'Overview', link: '/e3dc/' },
            { text: 'Getting Started', link: '/e3dc/getting-started' },
            { text: 'Requests', link: '/e3dc/requests' },
            { text: 'Polling', link: '/e3dc/polling' },
            { text: 'Typed Snapshots', link: '/e3dc/snapshots' },
            { text: 'Dashboard', link: '/e3dc/dashboard' },
          ],
        },
        {
          text: 'RSCP Protocol',
          items: [
            { text: 'Overview', link: '/e3dc/protocol/overview' },
            { text: 'Frame Format', link: '/e3dc/protocol/frame-format' },
            { text: 'Data Types', link: '/e3dc/protocol/data-types' },
            { text: 'Encryption', link: '/e3dc/protocol/encryption' },
            { text: 'Authentication', link: '/e3dc/protocol/authentication' },
          ],
        },
        {
          text: 'Tag Reference',
          collapsed: true,
          items: [
            { text: 'Overview', link: '/e3dc/protocol/tags/' },
            { text: 'EMS (energy)', link: '/e3dc/protocol/tags/ems' },
            { text: 'PVI (inverter)', link: '/e3dc/protocol/tags/pvi' },
            { text: 'BAT (battery)', link: '/e3dc/protocol/tags/bat' },
            { text: 'PM (power meter)', link: '/e3dc/protocol/tags/pm' },
            { text: 'DB (history)', link: '/e3dc/protocol/tags/db' },
            { text: 'WB (wallbox)', link: '/e3dc/protocol/tags/wb' },
            { text: 'DCDC (converter)', link: '/e3dc/protocol/tags/dcdc' },
            { text: 'INFO (device)', link: '/e3dc/protocol/tags/info' },
            { text: 'EP (emergency power)', link: '/e3dc/protocol/tags/ep' },
            { text: 'HA (home automation)', link: '/e3dc/protocol/tags/ha' },
            { text: 'SYS (system)', link: '/e3dc/protocol/tags/sys' },
            { text: 'UM (updates)', link: '/e3dc/protocol/tags/um' },
          ],
        },
      ],
      '/eiscp/': [
        {
          text: 'Guide',
          items: [
            { text: 'Overview', link: '/eiscp/' },
            { text: 'Getting Started', link: '/eiscp/getting-started' },
          ],
        },
        {
          text: 'Commands',
          items: [
            { text: 'Main Zone', link: '/eiscp/commands/main' },
            { text: 'Zone 2', link: '/eiscp/commands/zone2' },
            { text: 'Zone 3', link: '/eiscp/commands/zone3' },
            { text: 'Zone 4', link: '/eiscp/commands/zone4' },
            { text: 'Network and USB', link: '/eiscp/commands/net' },
            { text: 'Dock', link: '/eiscp/commands/dock' },
            { text: 'Port', link: '/eiscp/commands/port' },
            { text: 'Blu-ray', link: '/eiscp/commands/blueray' },
            { text: 'TV', link: '/eiscp/commands/tv' },
          ],
        },
      ],
      '/modbus/': [
        {
          text: 'Guide',
          items: [
            { text: 'Overview', link: '/modbus/' },
            { text: 'Getting Started', link: '/modbus/getting-started' },
            { text: 'Polling', link: '/modbus/polling' },
            { text: 'Streams', link: '/modbus/streams' },
          ],
        },
        {
          text: 'Reference',
          items: [
            { text: 'API', link: '/modbus/api' },
            { text: 'Architecture', link: '/modbus/architecture' },
            { text: 'Patchbay.Modbus vs NModbus', link: '/modbus/comparison' },
          ],
        },
      ],
      '/midea/': [
        {
          text: 'Guide',
          items: [
            { text: 'Overview', link: '/midea/' },
            { text: 'Getting Started', link: '/midea/getting-started' },
            { text: 'Cloud Login', link: '/midea/guide/cloud-login' },
            { text: 'Device Control', link: '/midea/guide/device-control' },
            { text: 'Observability', link: '/midea/guide/observability' },
          ],
        },
        {
          text: 'Reference',
          items: [
            { text: 'Architecture', link: '/midea/architecture' },
            { text: 'Client API', link: '/midea/reference/client-api' },
            { text: 'Cloud API', link: '/midea/reference/cloud-api' },
            { text: 'Device State', link: '/midea/reference/device-state' },
          ],
        },
      ],
      '/homeconnect/': [
        {
          text: 'Guide',
          items: [
            { text: 'Overview', link: '/homeconnect/' },
            { text: 'Getting Started', link: '/homeconnect/getting-started' },
            { text: 'Usage Patterns', link: '/homeconnect/usage-patterns' },
            { text: 'OAuth', link: '/homeconnect/oauth' },
          ],
        },
        {
          text: 'Reference',
          items: [
            { text: 'Builder', link: '/homeconnect/builder' },
          ],
        },
      ],
    },
    socialLinks: [
      { icon: 'github', link: 'https://github.com/Leberkas-org/Patchbay' },
    ],
    footer: {
      message: 'Released under the Apache 2.0 License.',
    },
  },
}))
