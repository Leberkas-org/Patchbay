import DefaultTheme from 'vitepress/theme'
import type { Theme } from 'vitepress'
import { useRoute } from 'vitepress'
import { watchEffect } from 'vue'
import './custom.css'

// Tag <html> with the library of the current section so custom.css can apply its accent
export default {
  extends: DefaultTheme,
  setup() {
    const route = useRoute()
    watchEffect(() => {
      if (typeof document === 'undefined') return
      const match = route.path.match(/\/(eiscp|modbus|midea|homeconnect|e3dc)\//)
      document.documentElement.dataset.library = match ? match[1] : 'patchbay'
    })
  },
} satisfies Theme
