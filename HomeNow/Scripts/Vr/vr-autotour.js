var VrAutoTour = (function () {

    var viewer = null
    var timer = null
    var running = false

    function init(v) {

        viewer = v

    }

    function start() {

        if (!viewer) return

        running = true

        var yaw = viewer.getYaw()

        timer = setInterval(function () {

            yaw += 0.2

            viewer.setYaw(yaw)

        }, 16)

    }

    function stop() {

        running = false

        if (timer) clearInterval(timer)

    }

    function toggle() {

        if (running) stop()
        else start()

    }

    return {

        init: init,
        start: start,
        stop: stop,
        toggle: toggle

    }

})()
