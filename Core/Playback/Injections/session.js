// Starts songs in YouTube Music's own player.
(function () {
    'use strict'

    const START_DELAY_MS = 200

    function disableLeavePrompt() {
        window.onbeforeunload = null
        if (window.__leafLeavePromptDisabled) return
        window.__leafLeavePromptDisabled = true
        window.addEventListener('beforeunload', (event) => {
            event.stopImmediatePropagation()
            delete event.returnValue
        }, true)
    }

    function playerApi() {
        const playerBar = document.querySelector('ytmusic-player-bar')
        return (playerBar && playerBar.playerApi_) || document.getElementById('movie_player')
    }

    function currentVideoId() {
        const api = playerApi()
        const data = api && typeof api.getVideoData === 'function' ? api.getVideoData() : null
        if (data && data.video_id) return data.video_id
        const playerBar = document.querySelector('ytmusic-player-bar')
        return (playerBar && playerBar.getAttribute('video-id')) || new URL(location.href).searchParams.get('v') || ''
    }

    function applyLockedVolume() {
        if (typeof window.__leafApplyLockedVolume === 'function') window.__leafApplyLockedVolume()
    }

    function startPlayback() {
        const api = playerApi()
        const isPlaying = api && typeof api.getPlayerState === 'function' && api.getPlayerState() === 1
        if (!isPlaying) {
            if (api && typeof api.playVideo === 'function') api.playVideo()
            const media = document.querySelector('#movie_player video, video') || document.querySelector('audio')
            if (media && media.paused) media.play().catch(() => {})
        }
        applyLockedVolume()
    }

    function loadInPlayer(videoId, playlistId, startSeconds) {
        const api = playerApi()
        if (!api || typeof api.loadVideoById !== 'function') return false
        if (currentVideoId() !== videoId) {
            try {
                api.loadVideoById({ videoId, list: playlistId || undefined, startSeconds: startSeconds || 0 })
            } catch {
                api.loadVideoById(videoId)
            }
            window.setTimeout(startPlayback, START_DELAY_MS)
        }
        if (typeof api.playVideo === 'function') api.playVideo()
        applyLockedVolume()
        return true
    }

    function openInApp(videoId, playlistId) {
        const app = document.querySelector('ytmusic-app')
        if (!app || typeof app.navigate !== 'function') return false
        app.navigate({ watchEndpoint: { videoId, playlistId: playlistId || undefined } })
        window.setTimeout(startPlayback, START_DELAY_MS)
        return true
    }

    disableLeavePrompt()

    window.__leafPlayVideo = function (videoId, playlistId, startSeconds) {
        window.__leafUserPaused = false
        try {
            return loadInPlayer(videoId, playlistId, startSeconds) || openInApp(videoId, playlistId)
        } catch {
            return false
        }
    }

    window.__leafOpenWatchLink = function (href) {
        const params = new URL(href, location.href).searchParams
        const videoId = params.get('v')
        if (!videoId) return false
        if (currentVideoId() !== videoId) return openInApp(videoId, params.get('list'))
        startPlayback()
        return true
    }
})()
