function trackVr(viewer, scene) {

    setInterval(function () {

        var pitch = viewer.getPitch()
        var yaw = viewer.getYaw()

        fetch("/VrAnalytics/Log", {

            method: "POST",
            headers: { 'Content-Type': 'application/json' },

            body: JSON.stringify({

                sceneKey: scene,
                pitch: pitch,
                yaw: yaw

            })

        })

    }, 3000)

}
