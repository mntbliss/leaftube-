(function () {
    'use strict'
    if (window.__leafVolumeLockVersion === 3) return
    window.__leafVolumeLockVersion = 3
    window.__leafVolumeLockInstalled = true

    function readStoredVolume() {
        try {
            const raw = sessionStorage.getItem('leafLockedVolume')
            if (raw === null || raw === '') return null
            const value = Number(raw)
            return Number.isFinite(value) ? Math.max(0, Math.min(1, value)) : null
        } catch {
            return null
        }
    }

    function readStoredMuted() {
        try {
            return sessionStorage.getItem('leafLockedMuted') === 'true'
        } catch {
            return false
        }
    }

    if (typeof window.__leafLockedVolume !== 'number') window.__leafLockedVolume = readStoredVolume()
    if (typeof window.__leafLockedMuted !== 'boolean') window.__leafLockedMuted = readStoredMuted()
    window.__leafVolumeLockApplying = false

    function mediaElements() {
        return Array.from(document.querySelectorAll('video, audio'))
    }

    function playerApi() {
        const playerBar = document.querySelector('ytmusic-player-bar')
        return (playerBar && playerBar.playerApi_) || document.getElementById('movie_player') || null
    }

    function applyLockedVolume() {
        if (typeof window.__leafLockedVolume !== 'number') return
        const level = Math.max(0, Math.min(1, window.__leafLockedVolume))
        const muted = !!window.__leafLockedMuted
        const apiVolume = Math.round(level * 100)
        window.__leafVolumeLockApplying = true
        try {
            mediaElements().forEach((mediaElement) => {
                if (Math.abs((mediaElement.volume || 0) - level) > 0.001) mediaElement.volume = level
                if (mediaElement.muted !== muted) mediaElement.muted = muted
            })
            const api = playerApi()
            if (api && typeof api.setVolume === 'function') {
                const current = typeof api.getVolume === 'function' ? api.getVolume() : null
                if (current !== apiVolume) api.setVolume(apiVolume)
            }
            if (api && typeof api.setMuted === 'function') api.setMuted(muted)
        } catch {}
        window.__leafVolumeLockApplying = false
    }

    window.__leafSetVolumeLock = function (level, muted) {
        if (typeof level === 'number' && Number.isFinite(level)) {
            window.__leafLockedVolume = Math.max(0, Math.min(1, level))
            try { sessionStorage.setItem('leafLockedVolume', String(window.__leafLockedVolume)) } catch {}
        }
        if (typeof muted === 'boolean') {
            window.__leafLockedMuted = muted
            try { sessionStorage.setItem('leafLockedMuted', muted ? 'true' : 'false') } catch {}
        }
        applyLockedVolume()
        return window.__leafLockedVolume
    }

    window.__leafApplyLockedVolume = applyLockedVolume

    function bindMedia(mediaElement) {
        if (!mediaElement || mediaElement.__leafVolumeBound) return
        mediaElement.__leafVolumeBound = true
        ;['loadstart', 'loadeddata', 'play', 'playing', 'volumechange'].forEach((eventName) => {
            mediaElement.addEventListener(eventName, () => {
                if (window.__leafVolumeLockApplying) return
                applyLockedVolume()
            })
        })
        applyLockedVolume()
    }

    function bindNewMedia() {
        mediaElements().forEach(bindMedia)
        applyLockedVolume()
    }

    bindNewMedia()
    window.addEventListener('yt-navigate-finish', bindNewMedia)
    if (window.MutationObserver) {
        const observer = new MutationObserver(bindNewMedia)
        observer.observe(document.documentElement, { childList: true, subtree: true })
    }
    setInterval(applyLockedVolume, 400)
})()
