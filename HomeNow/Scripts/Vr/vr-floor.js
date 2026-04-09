var VrFloor = (function () {

    var map = {}

    function register(scene, el) {
        map[scene] = el
    }

    function update(scene) {

        Object.keys(map).forEach(function (k) {

            if (k === scene)
                map[k].classList.add("active")
            else
                map[k].classList.remove("active")

        })

    }

    return {
        register: register,
        update: update
    }

})();