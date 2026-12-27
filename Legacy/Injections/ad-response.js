// Ads come from the same servers as the music, so they cannot be blocked by address.
// YouTube lists them in the player response: remove that list before the player reads it.
(function () {
    'use strict'
    if (window.__leafAdResponseInstalled) return
    window.__leafAdResponseInstalled = true

    const adFields = ['adPlacements', 'adSlots', 'playerAds', 'adBreakHeartbeatParams']

    function removeAds(response) {
        if (!response || typeof response !== 'object') return response
        const parts = Array.isArray(response) ? response : [response]
        for (const part of parts) {
            for (const player of [part, part && part.playerResponse]) {
                if (!player || typeof player !== 'object') continue
                for (const field of adFields) {
                    if (field in player) delete player[field]
                }
            }
        }
        return response
    }

    const parseJson = JSON.parse
    JSON.parse = function (...args) {
        return removeAds(parseJson.apply(this, args))
    }

    const readJson = Response.prototype.json
    Response.prototype.json = function () {
        return readJson.call(this).then(removeAds)
    }
})()
