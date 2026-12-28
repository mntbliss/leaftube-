(function () {
    'use strict'
    if (window.__leafVideoModeInstalled) return
    window.__leafVideoModeInstalled = true

    function playerPage() {
        return document.querySelector('ytmusic-player-page')
    }

    function playerBar() {
        return document.querySelector('ytmusic-player-bar')
    }

    function avToggle() {
        return document.querySelector('ytmusic-av-toggle')
    }

    function isVideoMode() {
        const page = playerPage()
        const bar = playerBar()
        const toggle = avToggle()
        const video = document.querySelector('#movie_player video, video.html5-main-video, video')
        return !!(
            (page && page.videoMode) ||
            (bar && bar.isVideo) ||
            document.body.classList.contains('video-mode') ||
            (page && page.hasAttribute('video-mode')) ||
            (toggle && toggle.getAttribute('is-video-playback-mode-selected') === 'true') ||
            (video && video.videoWidth > 0 && video.videoHeight > 0)
        )
    }

    function clickModeButton(wantVideo) {
        const toggle = avToggle()
        if (!toggle) return false
        const button = wantVideo
            ? toggle.querySelector('.video-button, button.video-button, [aria-label*="Video" i]')
            : toggle.querySelector('.song-button, .audio-button, button.song-button, [aria-label*="Song" i], [aria-label*="Audio" i]')
        if (!button) return false
        button.click()
        return true
    }

    window.__leafIsVideoMode = isVideoMode

    window.__leafSetVideoMode = function (wantVideo) {
        window.__leafWantVideoMode = !!wantVideo
        const page = playerPage()
        try {
            if (page && page.videoMode !== !!wantVideo) page.videoMode = !!wantVideo
        } catch {}
        const currentlyVideo = isVideoMode()
        if (!!wantVideo !== currentlyVideo || (wantVideo && !(page && page.videoMode)))
            clickModeButton(!!wantVideo)
        if (!wantVideo && currentlyVideo)
            clickModeButton(false)
        return isVideoMode()
    }

    function syncWantedMode() {
        if (typeof window.__leafWantVideoMode !== 'boolean') return
        const page = playerPage()
        const bar = playerBar()
        if (window.__leafWantVideoMode) {
            if (!(page && page.videoMode) && !(bar && bar.isVideo))
                window.__leafSetVideoMode(true)
            return
        }
        if ((page && page.videoMode) || (bar && bar.isVideo))
            window.__leafSetVideoMode(false)
    }

    syncWantedMode()
    setInterval(syncWantedMode, 1500)
})()
