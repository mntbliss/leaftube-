(function () {
    'use strict'
    window.__leafPlayerLayoutInstalled = true

    function playerPageOpen() {
        const layout = document.querySelector('ytmusic-app-layout')
        const state = layout && (layout.playerUiState || layout.getAttribute('player-ui-state'))
        if (state) return state === 'PLAYER_PAGE_OPEN' || state === 'FULLSCREEN'
        const page = document.querySelector('ytmusic-player-page')
        return !!(page && (page.playerPageOpen || page.hasAttribute('player-page-open')))
    }

    function mainPlayerBar() {
        return document.querySelector('ytmusic-app-layout > ytmusic-player-bar, ytmusic-app > ytmusic-app-layout ytmusic-player-bar:not(#top-player-bar)')
            || document.querySelector('ytmusic-player-bar:not(#top-player-bar)')
    }

    function queueStoreState() {
        const queue = document.querySelector('ytmusic-player-queue')
        const storeHost = queue && queue.queue && queue.queue.store
        const store = storeHost && (storeHost.store || storeHost)
        try {
            return store && typeof store.getState === 'function' ? store.getState() : null
        } catch {
            return null
        }
    }

    function clickFirst(selectors) {
        for (const selector of selectors) {
            const node = document.querySelector(selector)
            if (!node) continue
            const button = node.matches('button') ? node : node.querySelector('button') || node
            button.click()
            return true
        }
        return false
    }

    function textOf(value) {
        if (!value) return ''
        if (typeof value === 'string') return value.replace(/\s+/g, ' ').trim()
        if (value.simpleText) return String(value.simpleText).replace(/\s+/g, ' ').trim()
        if (Array.isArray(value.runs)) return value.runs.map((run) => run && run.text ? run.text : '').join('').replace(/\s+/g, ' ').trim()
        if (value.text) return textOf(value.text)
        return ''
    }

    function thumbOf(source, videoId) {
        const bags = []
        if (source) {
            if (Array.isArray(source.thumbnails)) bags.push(source.thumbnails)
            if (source.thumbnail && Array.isArray(source.thumbnail.thumbnails)) bags.push(source.thumbnail.thumbnails)
            if (source.thumbnailRenderer && source.thumbnailRenderer.thumbnail && Array.isArray(source.thumbnailRenderer.thumbnail.thumbnails))
                bags.push(source.thumbnailRenderer.thumbnail.thumbnails)
        }
        for (const thumbs of bags) {
            for (let index = thumbs.length - 1; index >= 0; index--) {
                const url = thumbs[index] && thumbs[index].url
                if (url) return url
            }
        }
        return videoId ? 'https://i.ytimg.com/vi/' + videoId + '/hqdefault.jpg' : ''
    }

    function pushTrack(tracks, seen, track) {
        if (!track) return
        const title = (track.title || '').trim()
        const href = track.href || (track.videoId ? 'https://music.youtube.com/watch?v=' + track.videoId : '')
        if (!title && !href) return
        if (title && title.length === 11 && /^[a-zA-Z0-9_-]+$/.test(title) && title === (track.videoId || '')) return
        const key = (href || '') + '|' + title
        if (seen.has(key) || (href && seen.has(href))) return
        seen.add(key)
        if (href) seen.add(href)
        tracks.push({
            title: title,
            subtitle: track.subtitle || '',
            thumbnailUrl: track.thumbnailUrl || (track.videoId ? 'https://i.ytimg.com/vi/' + track.videoId + '/hqdefault.jpg' : ''),
            href,
            duration: track.duration || ''
        })
    }

    function rendererOf(value) {
        if (!value || typeof value !== 'object') return null
        if (value.playlistPanelVideoRenderer) return value.playlistPanelVideoRenderer
        if (value.playlistPanelVideoWrapperRenderer) {
            const primary = value.playlistPanelVideoWrapperRenderer.primaryRenderer
            return primary && (primary.playlistPanelVideoRenderer || primary)
        }
        if (value.videoId || value.title || value.playlistItemData) return value
        return null
    }

    function trackFromRenderer(renderer) {
        if (!renderer) return null
        const videoId = renderer.videoId || (renderer.playlistItemData && renderer.playlistItemData.videoId) || ''
        return {
            videoId,
            title: textOf(renderer.title) || renderer.title || '',
            subtitle: textOf(renderer.shortBylineText) || textOf(renderer.longBylineText) || textOf(renderer.byline) || '',
            thumbnailUrl: thumbOf(renderer.thumbnail || renderer, videoId),
            href: videoId ? 'https://music.youtube.com/watch?v=' + videoId : '',
            duration: textOf(renderer.lengthText) || renderer.duration || ''
        }
    }

    function trackFromNode(node) {
        const data = node.data || node.__data || node.item || {}
        const fromData = trackFromRenderer(rendererOf(data) || data)
        const titleEl = node.querySelector('.song-title, yt-formatted-string.song-title, .title')
        const bylineEl = node.querySelector('.byline, yt-formatted-string.byline')
        const img = node.querySelector('img')
        const durationEl = node.querySelector('.duration, yt-formatted-string.duration')
        let thumbnailUrl = img ? (img.currentSrc || img.src || img.getAttribute('src') || '') : ''
        if (thumbnailUrl.startsWith('data:')) thumbnailUrl = ''
        const videoId = (fromData && fromData.videoId) || node.getAttribute('video-id') || data.videoId || ''
        if (!thumbnailUrl && videoId) thumbnailUrl = 'https://i.ytimg.com/vi/' + videoId + '/hqdefault.jpg'
        return {
            videoId,
            title: (titleEl && titleEl.textContent.trim()) || (fromData && fromData.title) || '',
            subtitle: (bylineEl && bylineEl.textContent.replace(/\s+/g, ' ').trim()) || (fromData && fromData.subtitle) || '',
            thumbnailUrl: thumbnailUrl || (fromData && fromData.thumbnailUrl) || '',
            href: videoId ? 'https://music.youtube.com/watch?v=' + videoId : ((fromData && fromData.href) || ''),
            duration: (durationEl && durationEl.textContent.trim()) || (fromData && fromData.duration) || ''
        }
    }

    function collectItems(source, tracks, seen) {
        if (!source) return
        const items = Array.isArray(source) ? source : (source.items || source.contents || source.queueItems || source.playlistItems)
        if (!Array.isArray(items)) return
        items.forEach((item) => {
            const renderer = rendererOf(item) || rendererOf(item && item.playlistPanelVideoRenderer)
            if (renderer) pushTrack(tracks, seen, trackFromRenderer(renderer))
            else if (typeof item === 'string') pushTrack(tracks, seen, { videoId: item, title: '', href: 'https://music.youtube.com/watch?v=' + item })
        })
    }

    window.__leafPlayerPageOpen = playerPageOpen

    window.__leafOpenPlayerPage = function () {
        if (playerPageOpen()) return true
        const bar = mainPlayerBar()
        const openButton = bar && (bar.querySelector('.toggle-player-page-button button, button[aria-label="Open player page"], [aria-label="Open player page"]'))
        if (openButton) openButton.click()
        else clickFirst([
            'ytmusic-app-layout > ytmusic-player-bar .toggle-player-page-button button',
            'ytmusic-player-bar:not(#top-player-bar) button[aria-label="Open player page"]',
            'ytmusic-player-page .player-expand-button'
        ])
        return playerPageOpen()
    }

    window.__leafReadQueue = function () {
        const tracks = []
        const seen = new Set()
        document.querySelectorAll('ytmusic-player-queue ytmusic-player-queue-item, ytmusic-player-queue-item, ytmusic-player-queue ytmusic-responsive-list-item-renderer, #automix-contents ytmusic-player-queue-item, ytmusic-automix-preview ytmusic-player-queue-item').forEach((node) => {
            pushTrack(tracks, seen, trackFromNode(node))
        })

        const queueEl = document.querySelector('ytmusic-player-queue')
        const page = document.querySelector('ytmusic-player-page')
        const app = document.querySelector('ytmusic-app')
        const bar = mainPlayerBar()
        const storeState = queueStoreState()
        const liveItems = app && app.queue && typeof app.queue.getItems === 'function' ? app.queue.getItems() : null
        ;[
            liveItems,
            storeState && storeState.queue && storeState.queue.items,
            storeState && storeState.queue && storeState.queue.automixItems,
            queueEl && (queueEl.itemsToRender || queueEl.visibleItems || queueEl.automixItems || queueEl.items || queueEl.displayedItems || queueEl.queueItems || queueEl.playlistItems),
            page && (page.autoMixItems || page.queue || page.queueItems || page.playlistItems),
            app && (app.queue || app.queueItems),
            bar && (bar.queue || bar.queueItems)
        ].forEach((source) => collectItems(source, tracks, seen))

        const api = (bar && bar.playerApi_) || document.getElementById('movie_player')
        let playlist = []
        let current = null
        try { playlist = api && typeof api.getPlaylist === 'function' ? (api.getPlaylist() || []) : [] } catch {}
        try { current = api && typeof api.getVideoData === 'function' ? api.getVideoData() : null } catch {}
        if (tracks.length <= 1 && Array.isArray(playlist) && playlist.length > 1) {
            playlist.forEach((videoId) => {
                const isCurrent = current && current.video_id === videoId
                pushTrack(tracks, seen, {
                    videoId,
                    title: isCurrent ? (current.title || '') : '',
                    subtitle: isCurrent ? (current.author || '') : '',
                    thumbnailUrl: 'https://i.ytimg.com/vi/' + videoId + '/hqdefault.jpg',
                    href: 'https://music.youtube.com/watch?v=' + videoId
                })
            })
        }

        if (tracks.length === 0 && current && current.video_id) {
            pushTrack(tracks, seen, {
                videoId: current.video_id,
                title: current.title || '',
                subtitle: current.author || '',
                thumbnailUrl: 'https://i.ytimg.com/vi/' + current.video_id + '/hqdefault.jpg',
                href: 'https://music.youtube.com/watch?v=' + current.video_id
            })
        }
        const currentId = current && current.video_id ? current.video_id : ''
        if (tracks.length > 1 && currentId) {
            window.__leafQueueCache = tracks
            window.__leafQueueCacheVideoId = currentId
        }
        if (tracks.length <= 1 && currentId && window.__leafQueueCacheVideoId === currentId && Array.isArray(window.__leafQueueCache) && window.__leafQueueCache.length > 1)
            return window.__leafQueueCache
        return tracks
    }

    window.__leafEnsureWatchQueue = async function (videoId) {
        const app = document.querySelector('ytmusic-app')
        const queue = app && app.queue
        const readCount = () => {
            const items = queue && typeof queue.getItems === 'function' ? queue.getItems() : []
            const state = queueStoreState()
            const automix = state && state.queue && state.queue.automixItems ? state.queue.automixItems.length : 0
            return (items ? items.length : 0) + automix
        }
        const wantedId = videoId || (document.getElementById('movie_player') && document.getElementById('movie_player').getVideoData && document.getElementById('movie_player').getVideoData().video_id) || ''
        if (wantedId && window.__leafQueueCacheVideoId && window.__leafQueueCacheVideoId !== wantedId) {
            window.__leafQueueCache = []
            window.__leafQueueCacheVideoId = ''
        }
        if (readCount() > 1 && (!wantedId || !window.__leafQueueCacheVideoId || window.__leafQueueCacheVideoId === wantedId))
            return readCount()
        const media = document.querySelector('#movie_player video, video.html5-main-video, video')
        const resumeAt = media && media.currentTime > 1 ? media.currentTime : 0
        const href = location.pathname + location.search
        const alreadyWatching = wantedId && href.includes('watch') && href.includes(wantedId)
        if (app && wantedId && !alreadyWatching) {
            try {
                if (typeof app.handleNavigationEndpoint === 'function')
                    app.handleNavigationEndpoint({ watchEndpoint: { videoId: wantedId } })
                else if (typeof app.navigate === 'function')
                    app.navigate({ watchEndpoint: { videoId: wantedId } })
            } catch {}
        }
        for (let attempt = 0; attempt < 12; attempt++) {
            window.__leafOpenPlayerPage()
            if (readCount() > 1) break
            await new Promise((resolve) => setTimeout(resolve, 120))
        }
        const player = document.getElementById('movie_player')
        const current = document.querySelector('#movie_player video, video.html5-main-video, video')
        if (resumeAt > 1 && current && current.currentTime + 1.5 < resumeAt) {
            try {
                if (player && typeof player.seekTo === 'function') player.seekTo(resumeAt, true)
                else current.currentTime = resumeAt
            } catch {}
        }
        if (typeof window.__leafApplyLockedVolume === 'function') window.__leafApplyLockedVolume()
        return readCount()
    }

    window.__leafHydrateQueue = async function (videoId) {
        await window.__leafEnsureWatchQueue(videoId)
        for (let attempt = 0; attempt < 10; attempt++) {
            window.__leafOpenPlayerPage()
            const tracks = window.__leafReadQueue()
            if (tracks.length > 1) return tracks.length
            await new Promise((resolve) => setTimeout(resolve, 160))
        }
        return window.__leafReadQueue().length
    }

    window.__leafRestorePlayerTab = function () {
        const tab = document.querySelector('ytmusic-player-page [tab-id="PLAYER"], ytmusic-player-page [tab-id="VIDEO"], ytmusic-player-page [tab-id="SONG"], ytmusic-player-page tp-yt-paper-tab[tab-id="PLAYER"]')
        if (tab) tab.click()
        return true
    }

    window.__leafOpenQueue = function () {
        return window.__leafHydrateQueue() > 0
    }

    window.__leafReadAutoplay = function () {
        const toggle = document.querySelector('ytmusic-player-queue tp-yt-paper-toggle-button, ytmusic-player-queue [aria-label*="Autoplay" i], ytmusic-automix-preview tp-yt-paper-toggle-button')
        if (!toggle) return null
        return toggle.hasAttribute('checked') || toggle.getAttribute('aria-pressed') === 'true' || toggle.checked === true
    }

    window.__leafSetAutoplay = function (enabled) {
        const toggle = document.querySelector('ytmusic-player-queue tp-yt-paper-toggle-button, ytmusic-player-queue [aria-label*="Autoplay" i], ytmusic-automix-preview tp-yt-paper-toggle-button')
        if (!toggle) return false
        const on = toggle.hasAttribute('checked') || toggle.getAttribute('aria-pressed') === 'true' || toggle.checked === true
        if (!!enabled !== !!on) toggle.click()
        return true
    }

    window.__leafMoveQueueItem = function (fromIndex, toIndex) {
        try {
            const app = document.querySelector('ytmusic-app')
            const queue = app && app.queue
            if (queue && typeof queue.moveItem === 'function') {
                queue.moveItem(fromIndex, toIndex)
                return true
            }
            if (queue && typeof queue.moveVideo === 'function') {
                queue.moveVideo(fromIndex, toIndex)
                return true
            }
            const items = Array.from(document.querySelectorAll('ytmusic-player-queue ytmusic-player-queue-item'))
            const fromItem = items[fromIndex]
            const toItem = items[toIndex]
            if (!fromItem || !toItem) return false
            if (fromIndex < toIndex) toItem.after(fromItem)
            else toItem.before(fromItem)
            return true
        } catch {
            return false
        }
    }

    window.__leafClosePlayerPage = function () {
        if (!playerPageOpen()) return true
        const bar = mainPlayerBar()
        const closeButton = bar && (bar.querySelector('.toggle-player-page-button button, button[aria-label="Close player page"], [aria-label="Close player page"]'))
        if (closeButton) closeButton.click()
        else clickFirst([
            'ytmusic-app-layout > ytmusic-player-bar .toggle-player-page-button button',
            'ytmusic-player-bar:not(#top-player-bar) button[aria-label="Close player page"]',
            'ytmusic-player-page .player-minimize-button',
            'ytmusic-player-page yt-icon-button.player-minimize-button',
            'ytmusic-player-page [aria-label*="Minimize" i]'
        ])
        return !playerPageOpen()
    }
})()
