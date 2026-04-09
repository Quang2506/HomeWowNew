var VrUI = (function () {

    function initMinimap() {

        document.querySelectorAll(".vr-room")
            .forEach(function (el) {

                el.addEventListener("click", function () {

                    var id = el.dataset.scene;

                    VrEngine.loadScene(id);

                });

            });

    }

    function updateMinimap(sceneId) {

        document.querySelectorAll(".vr-room")
            .forEach(function (el) {

                if (el.dataset.scene == sceneId)
                    el.classList.add("active");
                else
                    el.classList.remove("active");

            });

    }

    return {

        initMinimap: initMinimap,
        updateMinimap: updateMinimap

    };

})();