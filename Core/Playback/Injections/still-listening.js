(function () {
    'use strict'
    if (window.__leafStillListeningGuardInstalled) return
    window.__leafStillListeningGuardInstalled = true

    function refreshLact() {
        try {
            window._lact = Date.now()
        } catch {}
    }

    function isVisibleElement(element) {
        try {
            if (!element) return false
            if (element.hidden) return false
            if (element.getAttribute && element.getAttribute('aria-hidden') === 'true') return false
            const style = window.getComputedStyle ? window.getComputedStyle(element) : null
            if (style && (style.display === 'none' || style.visibility === 'hidden' || style.opacity === '0')) return false
            return !!(element.getClientRects && element.getClientRects().length)
        } catch {
            return false
        }
    }

    function clickPreferredButton(container) {
        try {
            const buttons = container.querySelectorAll('tp-yt-paper-button, yt-button-renderer button, button')
            for (let index = buttons.length - 1; index >= 0; index--) {
                const button = buttons[index]
                if (!button || button.disabled) continue
                if (!isVisibleElement(button)) continue
                button.click()
                return true
            }
        } catch {}
        return false
    }

    function stillListeningPrompt() {
        const prompts = document.querySelectorAll('ytmusic-you-there-renderer')
        for (let index = 0; index < prompts.length; index++) {
            if (isVisibleElement(prompts[index])) return prompts[index]
        }
        return null
    }

    function dismissStillListening() {
        try {
            const prompt = stillListeningPrompt()
            if (!prompt) return false
            return clickPreferredButton(prompt)
        } catch {}
        return false
    }

    function bindMediaFlags() {
        try {
            const mediaElement = document.querySelector('video') || document.querySelector('audio')
            if (!mediaElement || mediaElement.__leafPlaybackBound) return
            mediaElement.__leafPlaybackBound = true
            mediaElement.addEventListener('play', () => {
                window.__leafUserPaused = false
                window.__leafResumeAfterPrompt = false
            })
            mediaElement.addEventListener('pause', () => {
                window.setTimeout(() => {
                    if (stillListeningPrompt()) {
                        window.__leafResumeAfterPrompt = !window.__leafUserPaused
                        return
                    }
                    if (mediaElement.paused) window.__leafUserPaused = true
                }, 500)
            })
        } catch {}
    }

    function resumeAfterStillListening() {
        try {
            const mediaElement = document.querySelector('video') || document.querySelector('audio')
            if (!mediaElement || window.__leafUserPaused) return
            if (stillListeningPrompt()) return
            if (window.__leafResumeAfterPrompt && mediaElement.paused) {
                window.__leafResumeAfterPrompt = false
                mediaElement.play().catch(() => {})
            }
        } catch {}
    }

    refreshLact()
    bindMediaFlags()
    setInterval(() => {
        refreshLact()
        bindMediaFlags()
        if (stillListeningPrompt()) window.__leafResumeAfterPrompt = !window.__leafUserPaused
        dismissStillListening()
        resumeAfterStillListening()
    }, 12000)

    if (window.MutationObserver) {
        const observer = new MutationObserver(() => {
            if (stillListeningPrompt()) window.__leafResumeAfterPrompt = !window.__leafUserPaused
            dismissStillListening()
            resumeAfterStillListening()
        })
        observer.observe(document.documentElement || document.body, { childList: true, subtree: true })
    }
})()
