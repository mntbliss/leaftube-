(function () {
    'use strict'
    if (window.__leafAdsVersion === 2) return
    window.__leafAdsVersion = 2
    window.__leafAdsInstalled = true

    function playerRoot() {
        return document.getElementById('movie_player') || document.querySelector('.html5-video-player')
    }

    function isAdPlaying() {
        const player = playerRoot()
        if (!player) return false
        if (player.classList.contains('ad-showing') || player.classList.contains('ad-interrupting')) return true
        return !!document.querySelector('.ytp-ad-player-overlay, .ytp-ad-skip-button, .ytp-skip-ad-button, .ytp-ad-preview-container')
    }

    function clickSkip() {
        const skip = document.querySelector('.ytp-ad-skip-button, .ytp-skip-ad-button, .ytp-ad-skip-button-modern, .ytp-ad-overlay-close-button')
        if (skip) {
            skip.click()
            return true
        }
        return false
    }

    function finishAd() {
        const player = playerRoot()
        const video = document.querySelector('#movie_player video, video.html5-main-video, video')
        if (!video) return
        try { video.muted = true } catch {}
        try {
            if (typeof player?.skipAd === 'function') player.skipAd()
        } catch {}
        try {
            if (Number.isFinite(video.duration) && video.duration > 0 && video.duration < 180) {
                video.currentTime = Math.max(0, video.duration - 0.05)
            } else {
                video.playbackRate = 16
            }
        } catch {}
    }

    let wasAdPlaying = false

    function restorePlayback() {
        const video = document.querySelector('#movie_player video, video.html5-main-video, video')
        if (!video) return
        try {
            if (video.playbackRate > 2) video.playbackRate = 1
        } catch {}
        try {
            if (typeof window.__leafApplyLockedVolume === 'function') window.__leafApplyLockedVolume()
        } catch {}
    }

    function dismissPromos() {
        document.querySelectorAll('ytmusic-mealbar-promo-renderer, ytmusic-upsell-dialog-renderer, ytmusic-background-promo-renderer').forEach((node) => {
            const dismiss = node.querySelector('[aria-label*="Dismiss" i], [aria-label*="Close" i], .dismiss-button, #dismiss-button, button')
            if (dismiss) dismiss.click()
        })
    }

    function tick() {
        try {
            hideAds()
            dismissPromos()
            if (isAdPlaying()) {
                wasAdPlaying = true
                if (!clickSkip()) finishAd()
            } else if (wasAdPlaying) {
                wasAdPlaying = false
                restorePlayback()
            }
        } catch {}
    }

    // ad-response.js removes ads up front. If one still starts, keep it out of sight while it is skipped.
    function hideAds() {
        if (document.getElementById('leaf-ad-style') || !document.documentElement) return
        const style = document.createElement('style')
        style.id = 'leaf-ad-style'
        style.textContent = '.ad-showing video, .ad-interrupting video, .ytp-ad-module, .video-ads { opacity: 0 !important; }'
        document.documentElement.appendChild(style)
    }

    tick()
    setInterval(tick, 250)
    if (window.MutationObserver) {
        const observer = new MutationObserver(tick)
        observer.observe(document, { childList: true, subtree: true, attributes: true, attributeFilter: ['class'] })
    }
})()
