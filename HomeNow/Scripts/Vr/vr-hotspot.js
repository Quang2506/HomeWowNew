var VrHotspot = (function () {

    function walk(hotSpot, args) {

        if (!args || !args.sceneId) return;

        VrEngine.loadScene(args.sceneId);

    }

    return {

        walk: walk

    };

})();