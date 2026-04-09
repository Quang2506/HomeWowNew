var VrHotspotEditor = (function () {
    var viewerRef = null;
    var sceneIdRef = 0;
    var lastMarkerId = "__admin_hotspot_preview__";
    var isDragging = false;
    var downAt = 0;

    function setValue(selector, value) {
        var el = document.querySelector(selector);
        if (!el) return;

        el.value = value;

        if (typeof el.dispatchEvent === "function") {
            el.dispatchEvent(new Event("input", { bubbles: true }));
            el.dispatchEvent(new Event("change", { bubbles: true }));
        }
    }

    function round6(v) {
        return Math.round(v * 1000000) / 1000000;
    }

    function createAdminHotspot(hotSpotDiv) {
        if (!hotSpotDiv) return;

        hotSpotDiv.classList.add("nav-hotspot");

        while (hotSpotDiv.firstChild) {
            hotSpotDiv.removeChild(hotSpotDiv.firstChild);
        }

        var wrap = document.createElement("div");
        wrap.className = "ripple-wrap";

        var ring = document.createElement("div");
        ring.className = "ripple-ring";
        wrap.appendChild(ring);

        var core = document.createElement("div");
        core.className = "ripple-core";
        wrap.appendChild(core);

        hotSpotDiv.appendChild(wrap);
    }

    function removePreviewMarker() {
        if (!viewerRef || typeof viewerRef.removeHotSpot !== "function") return;

        try {
            viewerRef.removeHotSpot(lastMarkerId);
        } catch (e) { }
    }

    function addPreviewMarker(pitch, yaw) {
        if (!viewerRef || typeof viewerRef.addHotSpot !== "function") return;

        removePreviewMarker();

        try {
            viewerRef.addHotSpot({
                id: lastMarkerId,
                pitch: pitch,
                yaw: yaw,
                type: "info",
                text: "",
                cssClass: "nav-hotspot",
                createTooltipFunc: createAdminHotspot
            });
        } catch (e) { }
    }

    function writeCoords(pitch, yaw) {
        setValue("#Pitch", round6(pitch));
        setValue("#Yaw", round6(yaw));
        setValue("input[name='Pitch']", round6(pitch));
        setValue("input[name='Yaw']", round6(yaw));
    }

    function enable(viewer, sceneId) {
        viewerRef = viewer;
        sceneIdRef = sceneId || 0;

        if (!viewerRef || typeof viewerRef.on !== "function") return;

        viewerRef.on("mousedown", function () {
            isDragging = false;
            downAt = Date.now();
        });

        viewerRef.on("mousemove", function () {
            isDragging = true;
        });

        viewerRef.on("mouseup", function (event) {
            if (!viewerRef || !event) return;

            var elapsed = Date.now() - downAt;

            if (isDragging && elapsed > 120) {
                return;
            }

            var coords = viewerRef.mouseEventToCoords(event);
            if (!coords || coords.length < 2) return;

            var pitch = coords[0];
            var yaw = coords[1];

            writeCoords(pitch, yaw);
            addPreviewMarker(pitch, yaw);
        });
    }

    return {
        enable: enable,
        addPreviewMarker: addPreviewMarker,
        removePreviewMarker: removePreviewMarker
    };
})();