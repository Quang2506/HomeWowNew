function runVrPipeline(propertyId) {

    fetch("/Admin/VrAutoPipeline/Run?propertyId=" + propertyId)
        .then(r => r.text())
        .then(function (res) {

            alert(res)

        })

}
