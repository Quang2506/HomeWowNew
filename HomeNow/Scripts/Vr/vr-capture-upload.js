function uploadVr(propertyId, files) {

    var form = new FormData();

    for (var i = 0; i < files.length; i++)
        form.append("file" + i, files[i]);

    fetch("/Admin/VrCapture/Upload?propertyId=" + propertyId, {
        method: "POST",
        body: form
    })
        .then(r => r.json())
        .then(function () {

            alert("upload complete")

        })

}
