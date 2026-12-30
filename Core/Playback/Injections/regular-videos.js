// YouTube Music refuses videos that are not music, like most Shorts, with "Video unavailable".
// YouTube itself plays them, so the player asks for those again the way the YouTube site does.
(function () {
    'use strict'
    if (location.hostname !== 'music.youtube.com' || window.__leafRegularVideosInstalled) return
    window.__leafRegularVideosInstalled = true

    const PLAYER_PATH = '/youtubei/v1/player'
    const GZIP_START = 0x1f
    const request = window.fetch

    // YouTube can send its requests zipped.
    async function readBody(message) {
        const bytes = await message.arrayBuffer()
        if (new Uint8Array(bytes)[0] !== GZIP_START) return new TextDecoder().decode(bytes)
        return new Response(new Blob([bytes]).stream().pipeThrough(new DecompressionStream('gzip'))).text()
    }

    async function readStatus(response) {
        const player = await response.clone().json()
        return player.playabilityStatus && player.playabilityStatus.status
    }

    async function askAsYoutube(message) {
        const body = JSON.parse(await readBody(message))
        const client = body.context.client
        client.clientName = 'WEB'
        client.clientVersion = `2.${new Date().toISOString().slice(0, 10).replaceAll('-', '')}.01.00`
        client.originalUrl = `https://www.youtube.com/watch?v=${body.videoId}`
        const headers = new Headers(message.headers)
        headers.delete('content-encoding')
        headers.set('x-youtube-client-name', '1')
        headers.set('x-youtube-client-version', client.clientVersion)
        return request(message.url, { method: 'POST', headers, body: JSON.stringify(body), credentials: 'include' })
    }

    window.fetch = async function (input, init) {
        const url = String((input && input.url) || input)
        if (!url.includes(PLAYER_PATH)) return request.call(this, input, init)
        const message = new Request(input, init)
        const second = message.clone()
        const answer = await request(message)
        try {
            if (await readStatus(answer) !== 'UNPLAYABLE') return answer
            const other = await askAsYoutube(second)
            return await readStatus(other) === 'OK' ? other : answer
        } catch {
            return answer
        }
    }
})()
