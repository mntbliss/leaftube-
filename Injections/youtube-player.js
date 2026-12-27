(function () {
    'use strict'
    if (window.__leafYoutubePlayerInstalled) return
    window.__leafYoutubePlayerInstalled = true

    function playerApi() {
        return document.getElementById('movie_player') || null
    }

    function mediaElement() {
        return document.querySelector('#movie_player video.html5-main-video, #movie_player video, video.html5-main-video, video')
    }

    window.__leafYoutubePlay = function (videoId) {
        try {
            window.__leafUserPaused = false
            const api = playerApi()
            if (api && typeof api.loadVideoById === 'function' && videoId) {
                api.loadVideoById(videoId)
                if (typeof api.playVideo === 'function') api.playVideo()
                return 'player-api'
            }
            if (videoId) {
                location.href = 'https://www.youtube.com/watch?v=' + videoId
                return 'navigate'
            }
            return 'missing'
        } catch {
            return 'error'
        }
    }

    window.__leafYoutubePause = function () {
        const api = playerApi()
        const media = mediaElement()
        window.__leafUserPaused = true
        if (api && typeof api.pauseVideo === 'function') api.pauseVideo()
        if (media) media.pause()
    }

    window.__leafYoutubePlayPause = function () {
        const api = playerApi()
        const media = mediaElement()
        const state = api && typeof api.getPlayerState === 'function' ? api.getPlayerState() : -1
        const paused = state === 1 ? false : (media ? media.paused : true)
        if (!paused) {
            window.__leafYoutubePause()
            return
        }
        window.__leafUserPaused = false
        if (api && typeof api.playVideo === 'function') api.playVideo()
        if (media && media.paused) media.play().catch(() => {})
    }

    window.__leafYoutubeNowPlaying = function () {
        const api = playerApi()
        let data = null
        try { data = api && typeof api.getVideoData === 'function' ? api.getVideoData() : null } catch {}
        const media = mediaElement()
        const titleNode = document.querySelector('h1.ytd-watch-metadata yt-formatted-string, h1.title, .ytp-title-link')
        const channelNode = document.querySelector('#channel-name a, ytd-channel-name a, .ytp-title-channel')
        const videoId = (data && data.video_id) || new URL(location.href).searchParams.get('v') || ''
        const title = (data && data.title) || (titleNode && titleNode.textContent.trim()) || ''
        const channel = (data && data.author) || (channelNode && channelNode.textContent.trim()) || ''
        const error = document.querySelector('ytd-playability-error-supported-renderers, #player-error-message-container, .ytp-error')
        return {
            title,
            channel,
            thumbnailUrl: videoId ? 'https://i.ytimg.com/vi/' + videoId + '/hqdefault.jpg' : '',
            videoId,
            isVideo: true,
            positionSeconds: media && typeof media.currentTime === 'number' ? media.currentTime : 0,
            durationSeconds: media && typeof media.duration === 'number' ? media.duration : 0,
            progressPercent: media && media.duration ? Math.max(0, Math.min(100, (media.currentTime / media.duration) * 100)) : 0,
            isPaused: media ? Boolean(media.paused) : true,
            volumeLevel: media && typeof media.volume === 'number' ? media.volume : 0,
            isMuted: media ? Boolean(media.muted) : false,
            isLiked: false,
            watchUrl: location.href,
            playbackError: error ? (error.textContent || 'unavailable').replace(/\s+/g, ' ').trim() : ''
        }
    }

    window.__leafYoutubeVideoSize = function () {
        const media = mediaElement()
        return {
            width: media && media.videoWidth ? media.videoWidth : 0,
            height: media && media.videoHeight ? media.videoHeight : 0
        }
    }

    window.__leafYoutubeNext = function () {
        const api = playerApi()
        if (api && typeof api.nextVideo === 'function') {
            api.nextVideo()
            return
        }
        const button = document.querySelector('.ytp-next-button')
        if (button) button.click()
    }

    window.__leafYoutubePrevious = function () {
        const media = mediaElement()
        if (media && media.currentTime > 3) {
            media.currentTime = 0
            return
        }
        const api = playerApi()
        if (api && typeof api.previousVideo === 'function') {
            api.previousVideo()
            return
        }
        const button = document.querySelector('.ytp-prev-button')
        if (button) button.click()
    }

    window.__leafYoutubeLike = function () {
        const like = document.querySelector('like-button-view-model button, #segmented-like-button button, ytd-toggle-button-renderer button')
        if (like) like.click()
    }
})()
