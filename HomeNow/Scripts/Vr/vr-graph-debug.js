var VrGraphDebug = (function () {

    function draw(scenes) {

        console.log("Scene graph")

        scenes.forEach(function (s) {

            console.log("Scene:", s.sceneKey)

        })

    }

    return { draw: draw }

})();
