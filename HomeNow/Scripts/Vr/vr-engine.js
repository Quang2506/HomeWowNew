var VrEngine = (function () {

    var viewer = null
    var config = null

    function init(containerId, cfg) {

        config = cfg

        viewer = pannellum.viewer(containerId, cfg)

        viewer.on("scenechange", function (sceneId) {

            VrPreload.preloadNeighbors(sceneId, config)

            VrFloor.update(sceneId)

        })

    }

    function load(sceneId, pitch, yaw, hfov) {

        if (!viewer) return

        viewer.loadScene(sceneId, pitch, yaw, hfov)

    }

    function getViewer() {

        return viewer

    }

    return {

        init: init,
        load: load,
        viewer: getViewer

    }

})()