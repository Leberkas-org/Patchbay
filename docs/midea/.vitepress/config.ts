import { defineConfig } from 'vitepress'

export default defineConfig({
  title: 'TurboMidea',
  description: 'Reactive Akka.Streams client for Midea AC local LAN protocol',
  base: '/TurboMidea/',
  themeConfig: {
    nav: [
      { text: 'Getting Started', link: '/getting-started' },
      { text: 'Guide', link: '/guide/cloud-login' },
      { text: 'Reference', link: '/reference/client-api' },
      { text: 'Architecture', link: '/architecture' }
    ],
    sidebar: {
      '/guide/': [
        {
          text: 'Guide',
          items: [
            { text: 'Cloud Login', link: '/guide/cloud-login' },
            { text: 'Device Control', link: '/guide/device-control' },
            { text: 'Observability', link: '/guide/observability' }
          ]
        }
      ],
      '/reference/': [
        {
          text: 'Reference',
          items: [
            { text: 'Client API', link: '/reference/client-api' },
            { text: 'Cloud API', link: '/reference/cloud-api' },
            { text: 'Device State', link: '/reference/device-state' }
          ]
        }
      ]
    },
    socialLinks: [
      { icon: 'github', link: 'https://github.com/Leberkas-org/TurboMidea' }
    ],
    footer: {
      message: 'Released under the Apache-2.0 License.',
    }
  }
})
