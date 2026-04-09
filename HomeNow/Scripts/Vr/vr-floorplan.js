var VrFloorPlan = (function () {

function init(viewer){

    document.querySelectorAll(".floor-point")
    .forEach(function(el){

        el.addEventListener("click",function(){

            var scene=el.dataset.scene;

            viewer.loadScene(scene);

        });

    });

}

return {
    init:init
};


})();
