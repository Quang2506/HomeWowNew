var VrTour = (function () {
    var viewerRef = null;
    var timer = null;
    var running = false;
    var basePitch = 0;
    var phase = 0;

    function bindViewer(v) {
        viewerRef = v;
        try {
            basePitch = (viewerRef && typeof viewerRef.getPitch === "function") ? viewerRef.getPitch() : 0;
        } catch (e) {
            basePitch = 0;
        }
    }

    function start(v) {
        if (v) {
            bindViewer(v);
        }

        if (!viewerRef) return;

        stop();
        running = true;

        try {
            if (typeof viewerRef.startAutoRotate === "function") {
                viewerRef.startAutoRotate(-2.2);
            }
        } catch (e) { }

        phase = 0;

        timer = setInterval(function () {
            if (!viewerRef) return;

            phase += 0.08;

            var targetPitch = basePitch + Math.sin(phase) * 2.2;

            try {
                if (typeof viewerRef.setPitch === "function") {
                    viewerRef.setPitch(targetPitch);
                }
            } catch (e) { }
        }, 80);
    }

    function stop() {
        if (timer) {
            clearInterval(timer);
        }

        timer = null;
        running = false;

        try {
            if (viewerRef && typeof viewerRef.stopAutoRotate === "function") {
                viewerRef.stopAutoRotate();
            }
        } catch (e) { }
    }

    function toggle() {
        if (running) {
            stop();
        } else {
            start();
        }
    }

    function init(v) {
        bindViewer(v);

        try {
            if (viewerRef && typeof viewerRef.on === "function") {
                viewerRef.on("scenechange", function () {
                    try {
                        basePitch = (typeof viewerRef.getPitch === "function") ? viewerRef.getPitch() : 0;
                    } catch (e) {
                        basePitch = 0;
                    }

                    if (running) {
                        setTimeout(function () {
                            start();
                        }, 250);
                    }
                });
            }
        } catch (e) { }
    }

    function isRunning() {
        return running;
    }

    return {
        init: init,
        start: start,
        stop: stop,
        toggle: toggle,
        isRunning: isRunning
    };
})();

var VrAutoTour = VrTour;