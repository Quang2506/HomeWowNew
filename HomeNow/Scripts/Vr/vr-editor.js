var VrEditor = (function () {

    function enable(viewer, sceneId) {

        viewer.on("mousedown", function (event) {

            var coords = viewer.mouseEventToCoords(event)

            if (!coords) return

            var pitch = coords[0]
            var yaw = coords[1]

            console.log("NEW HOTSPOT", pitch, yaw)

            if (!confirm("Create hotspot here?"))
                return

            fetch("/Admin/VrHotspot/Create", {

                method: "POST",

                headers: {
                    "Content-Type": "application/json"
                },

                body: JSON.stringify({

                    sceneId: sceneId,
                    pitch: pitch,
                    yaw: yaw

                })

            })
                .then(r => r.json())
                .then(x => {

                    alert("Hotspot created")

                    location.reload()

                })

        })

    }

    return {

        enable: enable

    }

})()