var VrPreload = (function () {

    var loaded = {}

    function preload(url) {

        if (!url) return

        if (loaded[url]) return

        loaded[url] = true

        var img = new Image()

        img.src = url

    }

    function preloadNeighbors(sceneId, config) {

        var sc = config.scenes[sceneId]

        if (!sc || !sc.hotSpots) return

        sc.hotSpots.forEach(function (h) {

            if (!h.clickHandlerArgs) return

            var t = h.clickHandlerArgs.sceneId

            if (!t) return

            var pano = config.scenes[t].panorama

            preload(pano)

        })

    }

    return {

        preloadNeighbors: preloadNeighbors

    }

})()