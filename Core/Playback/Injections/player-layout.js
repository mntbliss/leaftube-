// Closes YouTube Music's own player page and sets its autoplay switch.
(function () {
    'use strict'

    const AUTOPLAY_SWITCH = 'ytmusic-player-queue tp-yt-paper-toggle-button, ytmusic-player-queue [aria-label*="Autoplay" i], ytmusic-automix-preview tp-yt-paper-toggle-button'
    const CLOSE_BUTTONS = [
        'ytmusic-app-layout > ytmusic-player-bar .toggle-player-page-button button',
        'ytmusic-player-bar:not(#top-player-bar) [aria-label="Close player page"]',
        'ytmusic-player-page .player-minimize-button',
        'ytmusic-player-page [aria-label*="Minimize" i]'
    ]

    window.__leafPlayerPageOpen = function () {
        const layout = document.querySelector('ytmusic-app-layout')
        const state = layout && (layout.playerUiState || layout.getAttribute('player-ui-state'))
        if (state) return state === 'PLAYER_PAGE_OPEN' || state === 'FULLSCREEN'
        const page = document.querySelector('ytmusic-player-page')
        return !!(page && (page.playerPageOpen || page.hasAttribute('player-page-open')))
    }

    window.__leafClosePlayerPage = function () {
        if (!window.__leafPlayerPageOpen()) return true
        const node = CLOSE_BUTTONS.map((selector) => document.querySelector(selector)).find(Boolean)
        if (node) (node.matches('button') ? node : node.querySelector('button') || node).click()
        return !window.__leafPlayerPageOpen()
    }

    window.__leafSetAutoplay = function (enabled) {
        const toggle = document.querySelector(AUTOPLAY_SWITCH)
        if (!toggle) return false
        const isOn = toggle.hasAttribute('checked') || toggle.getAttribute('aria-pressed') === 'true' || toggle.checked === true
        if (!!enabled !== isOn) toggle.click()
        return true
    }
})()
