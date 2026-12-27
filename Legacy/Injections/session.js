(function () {
    'use strict'
    const alreadyInstalled = !!window.__leafSessionInstalled
    window.__leafSessionInstalled = true

    function disableLeavePrompt() {
        try {
            window.onbeforeunload = null
            if (window.__leafLeavePromptDisabled) return
            window.__leafLeavePromptDisabled = true
            window.addEventListener('beforeunload', (event) => {
                event.stopImmediatePropagation()
                delete event.returnValue
            }, true)
        } catch {}
    }
    disableLeavePrompt()

    function currentVideoId() {
        try {
            const fromUrl = new URL(location.href).searchParams.get('v')
            if (fromUrl) return fromUrl
        } catch {}
        const playerBar = document.querySelector('ytmusic-player-bar')
        return (playerBar && playerBar.getAttribute('video-id')) || ''
    }

    function targetMatches(expectedUrl) {
        if (!expectedUrl) return false
        try {
            const target = new URL(expectedUrl, location.href)
            const current = new URL(location.href)
            if (target.pathname.startsWith('/watch')) {
                const wanted = target.searchParams.get('v')
                return !!wanted && currentVideoId() === wanted
            }
            if ((target.pathname.startsWith('/playlist') || target.pathname.includes('/browse/VL')) && (target.searchParams.get('list') || target.pathname.includes('/browse/VL'))) {
                const list = target.searchParams.get('list') || target.pathname.slice(target.pathname.indexOf('/browse/VL') + '/browse/VL'.length)
                return current.searchParams.get('list') === list || current.pathname.includes(list) || location.href.includes('VL' + list) || location.href.includes('list=' + list)
            }
            const targetPath = (target.pathname || '').toLowerCase()
            const currentPath = (current.pathname || '').toLowerCase()
            if (targetPath.startsWith('/browse/') || targetPath.startsWith('/channel/') || targetPath.startsWith('/profile')) {
                const browseId = targetPath.startsWith('/browse/')
                    ? targetPath.slice('/browse/'.length)
                    : targetPath.startsWith('/channel/')
                        ? targetPath.slice('/channel/'.length)
                        : targetPath.replace(/^\/profile\/?/, '')
                if (!browseId) return currentPath.startsWith('/profile') || currentPath.startsWith('/channel')
                if (currentPath.includes(browseId) || location.href.toLowerCase().includes(browseId)) return true
                return false
            }
            if (target.pathname.startsWith('/search')) {
                const wantedQuery = (target.searchParams.get('q') || '').replace(/\+/g, ' ')
                const actualQuery = (current.searchParams.get('q') || '').replace(/\+/g, ' ')
                return current.pathname.startsWith('/search') && actualQuery === wantedQuery
            }
            if (target.pathname.startsWith('/library')) {
                const wanted = target.pathname.replace(/\/$/, '') || '/library'
                const actual = current.pathname.replace(/\/$/, '') || '/'
                if (actual === wanted) return true
                if (wanted === '/library' && actual.startsWith('/library')) return true
                if (wanted.endsWith('/playlists') && (actual.includes('liked_playlists') || actual.includes('/library/playlists'))) return true
                if (wanted.endsWith('/songs') && (actual.includes('liked_videos') || actual.includes('/library/songs'))) return true
                if (wanted.endsWith('/albums') && (actual.includes('liked_albums') || actual.includes('/library/albums'))) return true
                if (wanted.endsWith('/artists') && (actual.includes('corpus_artists') || actual.includes('/library/artists'))) return true
                return false
            }
            const wantedPath = (target.pathname || '/').replace(/\/$/, '') || '/'
            const actualPath = (current.pathname || '/').replace(/\/$/, '') || '/'
            return actualPath === wantedPath
        } catch {
            return false
        }
    }

    function playerApi() {
        const playerBar = document.querySelector('ytmusic-player-bar')
        return (playerBar && playerBar.playerApi_) || document.getElementById('movie_player') || null
    }

    function currentPlayerVideoId() {
        const api = playerApi()
        try {
            const data = api && typeof api.getVideoData === 'function' ? api.getVideoData() : null
            if (data && data.video_id) return data.video_id
        } catch {}
        const playerBar = document.querySelector('ytmusic-player-bar')
        return (playerBar && (playerBar.getAttribute('video-id') || playerBar.videoId)) || currentVideoId()
    }

    function startWatchPlayback() {
        if (window.__leafWantPlayerPage && typeof window.__leafOpenPlayerPage === 'function') window.__leafOpenPlayerPage()
        const api = playerApi()
        const state = api && typeof api.getPlayerState === 'function' ? api.getPlayerState() : -1
        if (state === 1) {
            if (typeof window.__leafApplyLockedVolume === 'function') window.__leafApplyLockedVolume()
            return
        }
        if (api && typeof api.playVideo === 'function') {
            try { api.playVideo() } catch {}
        }
        const mediaElement = document.querySelector('#movie_player video, video.html5-main-video, video') || document.querySelector('audio')
        if (mediaElement && mediaElement.paused) mediaElement.play().catch(() => {})
        if (typeof window.__leafApplyLockedVolume === 'function') window.__leafApplyLockedVolume()
    }

    function loadVideoWithPlayer(videoId, playlistId, startSeconds) {
        const api = playerApi()
        if (!api) return false
        try {
            if (currentPlayerVideoId() === videoId) {
                if (typeof api.playVideo === 'function') api.playVideo()
                if (typeof window.__leafApplyLockedVolume === 'function') window.__leafApplyLockedVolume()
                return true
            }
            if (typeof api.loadVideoById === 'function') {
                if (playlistId || startSeconds) {
                    try { api.loadVideoById({ videoId, list: playlistId || undefined, startSeconds: startSeconds || 0 }) }
                    catch { api.loadVideoById(videoId) }
                } else {
                    api.loadVideoById(videoId)
                }
            } else if (typeof api.cueVideoById === 'function') {
                api.cueVideoById(videoId)
            } else {
                return false
            }
            if (typeof api.playVideo === 'function') api.playVideo()
            if (typeof window.__leafApplyLockedVolume === 'function') window.__leafApplyLockedVolume()
            window.setTimeout(startWatchPlayback, 200)
            return true
        } catch {
            try {
                if (typeof api.loadVideoById === 'function') {
                    if (playlistId) {
                        try { api.loadVideoById({ videoId, list: playlistId }) }
                        catch { api.loadVideoById(videoId) }
                    } else {
                        api.loadVideoById(videoId)
                    }
                }
                if (typeof api.playVideo === 'function') api.playVideo()
                if (typeof window.__leafApplyLockedVolume === 'function') window.__leafApplyLockedVolume()
                window.setTimeout(startWatchPlayback, 200)
                return true
            } catch {
                return false
            }
        }
    }

    function appNavigate(target) {
        const app = document.querySelector('ytmusic-app')
        if (!app || typeof app.navigate !== 'function') return false
        try {
            if (target.pathname.startsWith('/watch')) {
                const videoId = target.searchParams.get('v')
                if (!videoId) return false
                app.navigate({
                    watchEndpoint: {
                        videoId,
                        playlistId: target.searchParams.get('list') || undefined,
                    },
                })
                window.setTimeout(startWatchPlayback, 250)
                return true
            }
            if (target.pathname.startsWith('/playlist') && target.searchParams.get('list')) {
                const browseId = 'VL' + target.searchParams.get('list')
                try { app.navigate({ browseEndpoint: { browseId } }) } catch {}
                try { app.navigate(browseId) } catch {}
                return true
            }
            if (target.pathname.startsWith('/browse/')) {
                const browseId = target.pathname.slice('/browse/'.length)
                try { app.navigate({ browseEndpoint: { browseId } }) } catch {}
                try { app.navigate(browseId) } catch {}
                return true
            }
            if (target.pathname === '/explore') {
                app.navigate('FEmusic_explore')
                return true
            }
            if (target.pathname.startsWith('/library/playlists')) {
                app.navigate('FEmusic_liked_playlists')
                return true
            }
            if (target.pathname.startsWith('/library/songs')) {
                app.navigate('FEmusic_liked_videos')
                return true
            }
            if (target.pathname.startsWith('/library/albums')) {
                app.navigate('FEmusic_liked_albums')
                return true
            }
            if (target.pathname.startsWith('/library/artists')) {
                app.navigate('FEmusic_library_corpus_artists')
                return true
            }
            if (target.pathname.startsWith('/library')) {
                app.navigate('FEmusic_library_landing')
                return true
            }
            if (target.pathname.startsWith('/search')) {
                app.navigate({ searchEndpoint: { query: target.searchParams.get('q') || '' } })
                return true
            }
            const navigatePath = (target.pathname || '').toLowerCase()
            if (navigatePath.startsWith('/channel/')) {
                const channelId = target.pathname.slice('/channel/'.length).split('/')[0]
                try { app.navigate({ browseEndpoint: { browseId: channelId } }) } catch {}
                try { app.navigate(channelId) } catch {}
                return true
            }
            if (navigatePath.startsWith('/profile')) {
                const profileId = target.pathname.replace(/^\/profile\/?/, '').split('/')[0]
                if (profileId) {
                    try { app.navigate({ browseEndpoint: { browseId: profileId } }) } catch {}
                    try { app.navigate(profileId) } catch {}
                    return true
                }
            }
            if (target.pathname === '/' || target.pathname === '') {
                app.navigate('FEmusic_home')
                return true
            }
            return false
        } catch {
            return false
        }
    }

    function findHomeCardLink(target) {
        const videoId = target.pathname.startsWith('/watch') ? target.searchParams.get('v') : ''
        const listId = target.searchParams.get('list') || (target.pathname.includes('/browse/VL') ? target.pathname.slice(target.pathname.indexOf('/browse/VL') + '/browse/VL'.length) : '')
        const browseId = target.pathname.startsWith('/browse/') ? target.pathname.slice('/browse/'.length) : ''
        const links = Array.from(document.querySelectorAll('a[href]'))
        return links.find((link) => {
            try {
                const href = new URL(link.href, location.href)
                if (videoId) return href.pathname.startsWith('/watch') && href.searchParams.get('v') === videoId
                if (listId) {
                    if (href.pathname.startsWith('/watch')) return false
                    return href.searchParams.get('list') === listId || href.pathname.includes(listId) || href.href.includes('VL' + listId)
                }
                if (browseId) return href.pathname.includes(browseId)
                return href.pathname + href.search === target.pathname + target.search
            } catch {
                return false
            }
        }) || null
    }

    function clickHomeCard(target) {
        const match = findHomeCardLink(target)
        if (!match) return false
        const card = match.closest('ytmusic-two-row-item-renderer, ytmusic-responsive-list-item-renderer, ytmusic-carousel-shelf-basic-header-renderer')
        if (target.pathname.startsWith('/watch') && card) {
            const playButton = card.querySelector('ytmusic-play-button-renderer button, ytmusic-play-button-renderer, .music-play-button, [aria-label*="Play" i]')
            if (playButton) {
                playButton.click()
                window.setTimeout(startWatchPlayback, 250)
                return true
            }
        }
        match.click()
        if (target.pathname.startsWith('/watch')) window.setTimeout(startWatchPlayback, 250)
        return true
    }

    function itemVideoId(node) {
        const data = node.data || {}
        return data.videoId ||
            data.playlistItemData?.videoId ||
            data.navigationEndpoint?.watchEndpoint?.videoId ||
            data.thumbnailOverlay?.musicItemThumbnailOverlayRenderer?.content?.musicPlayButtonRenderer?.playNavigationEndpoint?.watchEndpoint?.videoId ||
            data.overlay?.musicItemThumbnailOverlayRenderer?.content?.musicPlayButtonRenderer?.playNavigationEndpoint?.watchEndpoint?.videoId ||
            node.getAttribute('video-id') ||
            ''
    }

    function clickSongNode(videoId) {
        const nodes = document.querySelectorAll('ytmusic-responsive-list-item-renderer, ytmusic-two-row-item-renderer, ytmusic-player-queue-item')
        for (const node of nodes) {
            const id = itemVideoId(node)
            const link = node.querySelector('a[href*="watch?v="]')
            const linkId = link ? new URL(link.href, location.href).searchParams.get('v') : ''
            if (id !== videoId && linkId !== videoId) continue
            const playButton = node.querySelector('ytmusic-play-button-renderer button, ytmusic-play-button-renderer, #play-button, .music-play-button, [aria-label*="Play" i]')
            if (playButton) {
                playButton.click()
                window.setTimeout(startWatchPlayback, 200)
                return 'click-play'
            }
            if (link) {
                link.click()
                window.setTimeout(startWatchPlayback, 200)
                return 'click-link'
            }
            node.click()
            window.setTimeout(startWatchPlayback, 200)
            return 'click-node'
        }
        return ''
    }

    window.__leafPlayVideo = function (videoId, playlistId, startSeconds) {
        try {
            if (!videoId) return 'missing'
            window.__leafUserPaused = false
            if (loadVideoWithPlayer(videoId, playlistId, startSeconds)) return 'player-api'
            const app = document.querySelector('ytmusic-app')
            if (app && typeof app.navigate === 'function') {
                app.navigate({
                    watchEndpoint: {
                        videoId,
                        playlistId: playlistId || undefined,
                    },
                })
                window.setTimeout(startWatchPlayback, 250)
                return 'navigate-app'
            }
            const clicked = clickSongNode(videoId)
            if (clicked) return clicked
            return window.__leafNavigate('https://music.youtube.com/watch?v=' + videoId + (playlistId ? '&list=' + playlistId : ''))
        } catch {
            return 'error'
        }
    }

    window.__leafNavigate = function (targetUrl) {
        try {
            const target = new URL(targetUrl, location.href)
            if (!String(location.hostname).includes('youtube.com')) return 'blocked'
            if (target.origin !== location.origin) return 'blocked'
            const next = target.pathname + target.search
            const current = location.pathname + location.search
            if (current === next || targetMatches(target.href)) {
                if (target.pathname.startsWith('/watch')) startWatchPlayback()
                return 'same'
            }
            if (!target.pathname.startsWith('/watch') && typeof window.__leafClosePlayerPage === 'function') {
                window.__leafClosePlayerPage()
            }
            if (!target.pathname.startsWith('/watch') && clickHomeCard(target)) return 'click'
            if (appNavigate(target)) return 'navigate-app'
            return 'missing'
        } catch {
            return 'error'
        }
    }

    window.__leafSelectedSearchTab = function () {
        try {
            const chips = Array.from(document.querySelectorAll('ytmusic-chip-cloud-chip-renderer, yt-chip-cloud-chip-renderer'))
            const selected = chips.find((chip) => chip.hasAttribute('selected') || chip.getAttribute('aria-selected') === 'true' || chip.classList.contains('selected') || !!chip.querySelector('[aria-selected="true"], [selected]'))
            return selected ? (selected.textContent || '').replace(/\s+/g, ' ').trim() : ''
        } catch {
            return ''
        }
    }

    window.__leafSearchResultCount = function () {
        try {
            return document.querySelectorAll('ytmusic-search-page ytmusic-responsive-list-item-renderer, ytmusic-search-page ytmusic-two-row-item-renderer').length
        } catch {
            return 0
        }
    }

    window.__leafExpandSearchResults = function () {
        try {
            const showMore = Array.from(document.querySelectorAll('ytmusic-search-page button, ytmusic-search-page yt-button-renderer, ytmusic-search-page tp-yt-paper-button')).find((button) => /show more|more results/i.test(button.textContent || button.getAttribute('aria-label') || ''))
            if (showMore) showMore.click()
            const roots = [
                document.querySelector('ytmusic-search-page'),
                document.querySelector('ytmusic-app-layout #content'),
                document.querySelector('#contents'),
                document.scrollingElement,
                document.documentElement,
                document.body
            ].filter(Boolean)
            roots.forEach((root) => {
                try { root.scrollTop = root.scrollHeight } catch {}
            })
            window.scrollTo(0, Math.max(document.body.scrollHeight, document.documentElement.scrollHeight))
            return window.__leafSearchResultCount()
        } catch {
            return 0
        }
    }

    window.__leafSelectSearchTab = function (label) {
        try {
            const wanted = String(label || '').trim().toLowerCase()
            const chips = Array.from(document.querySelectorAll('ytmusic-chip-cloud-chip-renderer, yt-chip-cloud-chip-renderer'))
            const chipLabel = (chip) => (chip.textContent || '').replace(/\s+/g, ' ').trim().toLowerCase()
            const isSelected = (chip) => chip.hasAttribute('selected') || chip.getAttribute('aria-selected') === 'true' || chip.classList.contains('selected') || !!chip.querySelector('[aria-selected="true"], [selected]')
            const clickChip = (chip) => {
                const button = chip.querySelector('button, [role="tab"], yt-formatted-string') || chip
                button.click()
            }
            if (!wanted || wanted === 'all') {
                const selected = chips.find(isSelected)
                if (selected) clickChip(selected)
                return 'all'
            }
            const match = chips.find((chip) => chipLabel(chip) === wanted)
            if (!match) return 'missing'
            if (!isSelected(match)) clickChip(match)
            return 'clicked'
        } catch {
            return 'error'
        }
    }

    window.__leafOpenHomeCard = function (targetUrl) {
        try {
            const target = new URL(targetUrl, location.href)
            if (!target.pathname.startsWith('/watch') && typeof window.__leafClosePlayerPage === 'function') {
                window.__leafClosePlayerPage()
            }
            if (clickHomeCard(target)) return 'click'
            return window.__leafNavigate(target.href)
        } catch {
            return 'error'
        }
    }

    function browseContentVisible() {
        const playerOpen = typeof window.__leafPlayerPageOpen === 'function' && window.__leafPlayerPageOpen()
        if (playerOpen) return false
        const path = location.pathname || ''
        if (path === '/' || path === '') return false
        return !!document.querySelector('ytmusic-playlist-shelf-renderer, ytmusic-responsive-header-renderer, ytmusic-detail-header-renderer, ytmusic-browse-response[page-type], ytmusic-two-column-browse-results-renderer')
    }

    function revealPageImages() {
        document.querySelectorAll('ytmusic-browse-response ytmusic-two-row-item-renderer img, ytmusic-browse-response ytmusic-responsive-list-item-renderer img, ytmusic-browse-response ytmusic-carousel img, ytmusic-playlist-shelf-renderer img').forEach((img) => {
            const lazy = img.getAttribute('data-src') || img.getAttribute('data-thumb') || ''
            if (lazy && (!img.getAttribute('src') || String(img.getAttribute('src')).startsWith('data:'))) img.src = lazy
        })
    }

    if (!alreadyInstalled) {
        revealPageImages()
        setInterval(revealPageImages, 1500)
        window.addEventListener('yt-navigate-finish', revealPageImages)
    }

    window.__leafPageHasContent = function (expectedUrl) {
        if (expectedUrl && targetMatches(expectedUrl)) return true
        if (expectedUrl) {
            try {
                const target = new URL(expectedUrl, location.href)
                if (!target.pathname.startsWith('/watch') && browseContentVisible()) return true
            } catch {}
            return false
        }
        if (document.querySelector('ytmusic-app') && document.querySelector('ytmusic-browse-response, ytmusic-search-page, ytmusic-player-page, ytmusic-carousel-shelf-renderer, ytmusic-two-row-item-renderer, ytmusic-responsive-list-item-renderer, ytmusic-playlist-shelf-renderer')) {
            return true
        }
        return !!document.querySelector('ytmusic-app')
    }

    function playlistContentMatches(expectedUrl) {
        try {
            const target = new URL(expectedUrl, location.href)
            const list = target.searchParams.get('list')
                || (target.pathname.includes('/browse/VL') ? target.pathname.slice(target.pathname.indexOf('/browse/VL') + '/browse/VL'.length) : '')
            if (!list) return true
            const items = Array.from(document.querySelectorAll('ytmusic-playlist-shelf-renderer ytmusic-responsive-list-item-renderer, ytmusic-shelf-renderer ytmusic-responsive-list-item-renderer'))
            if (!items.length) return false
            return items.slice(0, 8).some((node) => {
                const data = node.data || {}
                const playlistId = data.playlistId || data.playlistItemData?.playlistId || data.navigationEndpoint?.watchEndpoint?.playlistId || ''
                const href = node.querySelector('a[href*="list="]')?.href || ''
                return playlistId === list || href.includes('list=' + list) || location.href.includes('list=' + list) && href.includes(list)
            }) || items.slice(0, 8).some((node) => {
                const href = node.querySelector('a[href*="watch"]')?.href || ''
                return href.includes('list=' + list)
            })
        } catch {
            return false
        }
    }

    window.__leafPageReady = function (expectedUrl) {
        if (expectedUrl && !targetMatches(expectedUrl)) return false
        const path = location.pathname || ''
        if (path.startsWith('/watch')) return !!(document.querySelector('video') || document.querySelector('audio') || document.querySelector('ytmusic-player-bar .title'))
        if (path.startsWith('/search')) {
            return !!document.querySelector('ytmusic-search-page ytmusic-responsive-list-item-renderer, ytmusic-search-page ytmusic-two-row-item-renderer, ytmusic-search-page ytmusic-card-shelf-renderer, ytmusic-search-page ytmusic-shelf-renderer, ytmusic-search-page ytmusic-carousel-shelf-renderer')
        }
        if (expectedUrl && (path.startsWith('/playlist') || path.includes('/browse/VL') || path.includes('/browse/MPRE') || (location.href || '').includes('list='))) {
            return playlistContentMatches(expectedUrl)
        }
        return !!document.querySelector('ytmusic-two-row-item-renderer, ytmusic-responsive-list-item-renderer, ytmusic-playlist-shelf-renderer, ytmusic-carousel-shelf-renderer, ytmusic-shelf-renderer, ytmusic-immersive-header-renderer, ytmusic-header-renderer, ytmusic-visual-header-renderer')
    }
})()
