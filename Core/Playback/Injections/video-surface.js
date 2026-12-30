(function () {
    'use strict'

    function findVideo() {
        return document.querySelector('#movie_player video.html5-main-video, #movie_player video, video.html5-main-video, video')
    }

    function findPlayer() {
        return document.getElementById('movie_player') || document.querySelector('ytmusic-player')
    }

    function rememberHome(player) {
        if (!player || (window.__leafVideoPlayerHome && window.__leafVideoPlayerHome.player === player)) return
        window.__leafVideoPlayerHome = {
            player,
            parent: player.parentElement,
            next: player.nextSibling
        }
    }

    function restorePlayerHome() {
        const home = window.__leafVideoPlayerHome
        const player = (home && home.player) || document.getElementById('movie_player')
        if (!player) return
        if (home && home.parent && home.parent.isConnected && player.parentElement !== home.parent) {
            if (home.next && home.next.parentElement === home.parent) home.parent.insertBefore(player, home.next)
            else home.parent.appendChild(player)
        }
        player.style.removeProperty('position')
        player.style.removeProperty('inset')
        player.style.removeProperty('width')
        player.style.removeProperty('height')
        player.style.removeProperty('z-index')
        player.style.removeProperty('visibility')
        player.style.removeProperty('background')
        window.__leafVideoPlayerHome = null
    }

    function videoOnScreen(video) {
        const rect = video.getBoundingClientRect()
        return rect.width > 40 && rect.height > 40 && rect.bottom > 8 && rect.right > 8 && rect.top < window.innerHeight - 8
    }

    function applyPinStyles(player, video) {
        const styleId = 'leaf-video-surface-style'
        let style = document.getElementById(styleId)
        if (!style) {
            style = document.createElement('style')
            style.id = styleId
            document.documentElement.appendChild(style)
        }
        style.textContent = `
            html, body {
                background: #000 !important;
                overflow: hidden !important;
            }
            body, body * { visibility: hidden !important; }
            #movie_player, #movie_player video, ytmusic-player, ytmusic-player video, video.html5-main-video {
                visibility: visible !important;
            }
            #movie_player .ytp-chrome-top,
            #movie_player .ytp-chrome-bottom,
            #movie_player .ytp-gradient-top,
            #movie_player .ytp-gradient-bottom,
            #movie_player .ytp-large-play-button,
            #movie_player .ytp-pause-overlay,
            #movie_player .ytp-cued-thumbnail-overlay,
            #movie_player .ytp-spinner,
            #movie_player .ytp-bezel,
            #movie_player .ytp-tooltip,
            #movie_player .ytp-cards-teaser,
            #movie_player .ytp-ce-element {
                visibility: hidden !important;
                display: none !important;
                opacity: 0 !important;
            }
            #movie_player, ytmusic-player, #movie_player video.html5-main-video, ytmusic-player video.html5-main-video, video.html5-main-video {
                position: fixed !important;
                inset: 0 !important;
                left: 0 !important;
                top: 0 !important;
                right: 0 !important;
                bottom: 0 !important;
                width: 100% !important;
                height: 100% !important;
                max-width: none !important;
                max-height: none !important;
                object-fit: contain !important;
                background: #000 !important;
                background-repeat: no-repeat !important;
                z-index: 2147483647 !important;
                transform: none !important;
                margin: 0 !important;
                padding: 0 !important;
            }
        `
        const width = Math.max(1, window.innerWidth) + 'px'
        const height = Math.max(1, window.innerHeight) + 'px'
        if (player) {
            player.style.setProperty('position', 'fixed', 'important')
            player.style.setProperty('inset', '0', 'important')
            player.style.setProperty('left', '0', 'important')
            player.style.setProperty('top', '0', 'important')
            player.style.setProperty('width', width, 'important')
            player.style.setProperty('height', height, 'important')
            player.style.setProperty('z-index', '2147483647', 'important')
            player.style.setProperty('visibility', 'visible', 'important')
            player.style.setProperty('background', '#000', 'important')
            player.style.setProperty('transform', 'none', 'important')
        }
        video.style.setProperty('position', 'fixed', 'important')
        video.style.setProperty('inset', '0', 'important')
        video.style.setProperty('left', '0', 'important')
        video.style.setProperty('top', '0', 'important')
        video.style.setProperty('width', width, 'important')
        video.style.setProperty('height', height, 'important')
        video.style.setProperty('object-fit', 'contain', 'important')
        video.style.setProperty('background', '#000', 'important')
        video.style.setProperty('background-repeat', 'no-repeat', 'important')
        video.style.setProperty('z-index', '2147483647', 'important')
        video.style.setProperty('visibility', 'visible', 'important')
        video.style.setProperty('transform', 'none', 'important')
        document.querySelectorAll('video').forEach(function (element) {
            if (element === video) return
            element.style.setProperty('visibility', 'hidden', 'important')
        })
    }

    function videoFillsViewport(video) {
        const rect = video.getBoundingClientRect()
        return rect.width >= window.innerWidth * 0.92 && rect.height >= window.innerHeight * 0.92
    }

    function pinVideoSurface() {
        const video = findVideo()
        if (!video || video.videoWidth <= 0 || video.videoHeight <= 0) return false
        window.__leafVideoSurfaceWanted = true
        const player = findPlayer() || video
        rememberHome(player)
        if (player.parentElement !== document.documentElement)
            document.documentElement.appendChild(player)
        applyPinStyles(player, video)
        return videoFillsViewport(video)
    }

    // Fades the video into one color, or out of it. The app cannot make the web view see-through itself:
    // what is behind its own window would shine through, and that is white.
    window.__leafTintVideo = function (color, isTinted, durationMs) {
        const id = 'leaf-video-tint'
        let tint = document.getElementById(id)
        if (!tint) {
            if (!isTinted) return
            tint = document.createElement('div')
            tint.id = id
            tint.style.cssText = 'position:fixed;inset:0;opacity:0;visibility:visible;pointer-events:none;z-index:2147483647'
        }
        // The last element is above the player. Moving it again would restart the fade.
        if (document.documentElement.lastElementChild !== tint) document.documentElement.appendChild(tint)
        tint.style.background = color
        tint.style.transition = 'none'
        tint.style.opacity = getComputedStyle(tint).opacity
        tint.getBoundingClientRect()
        tint.style.transition = 'opacity ' + durationMs + 'ms ease'
        tint.style.opacity = isTinted ? '1' : '0'
    }

    window.__leafPinVideoSurface = pinVideoSurface
    window.__leafClearVideoSurface = function () {
        window.__leafVideoSurfaceWanted = false
        const style = document.getElementById('leaf-video-surface-style')
        if (style) style.remove()
        const hidden = document.getElementById('leaf-hidden-player-style')
        if (hidden) hidden.remove()
        const tint = document.getElementById('leaf-video-tint')
        if (tint) tint.remove()
        restorePlayerHome()
    }

    if (!window.__leafVideoPinWatch) {
        window.__leafVideoPinWatch = setInterval(function () {
            if (window.__leafVideoSurfaceWanted) pinVideoSurface()
        }, 350)
    }
})()
