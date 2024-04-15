$(document).ready(function () {
    $("#Mention_id").chosen();
    $('#typeSelect').change(function () {
        var selectedType = $('#typeSelect').val();
        if (selectedType === "2") {
            $('#sendReceiveOptions').show();
            $('#receiverInput').hide();
            $('#senderInput').hide();
        } else {
            $('#sendReceiveOptions').hide();
            $('#receiverInput').hide();
            $('#senderInput').hide();
        }
    });

    $('#ReceiverOrSender').change(function () {
        var selectedType = $('#ReceiverOrSender').val();
        if (selectedType === "Receiver") {
            $('#receiverInput').show();
            $('#senderInput').hide();
        } else if (selectedType === "Sender") {
            $('#senderInput').show();
            $('#receiverInput').hide();
        } else {
            $('#receiverInput').hide();
            $('#senderInput').hide();
        }
    });

    $('#btn-upload').click(function () {
        $('#uploader').click();
    })

    //$('#uploader').change(function () {
    //    var file = $('#uploader')[0].files[0].name;
    //    $('#filename').text(file);
    //});

    $('#uploader').change(function () {
        var files = this.files;
        for (var i = 0; i < files.length; i++) {
            var file = files[i];
            var fileType = file.name;
            var reader = new FileReader();

            reader.onloadend = function () {
                var imageElement = document.createElement('img');
                var linkElement = document.createElement('a');
                var divElement = document.createElement('div');
                var coverElement = document.createElement('div');
                var removeElement = document.createElement('button');
                if (fileType.includes('.jpg')) {
                    linkElement.href = reader.result;
                    linkElement.classList.add('fancybox');
                    linkElement.setAttribute('data-fancybox', 'gallery');
                    imageElement.src = '/images/svgiconfile/jpg.svg';
                } else if (fileType.includes('.doc')) {
                    linkElement.href = reader.result;
                    imageElement.src = '/images/svgiconfile/doc.svg';
                } else if (fileType.includes('.docx')) {
                    linkElement.href = reader.result;
                    imageElement.src = '/images/svgiconfile/docx.svg';
                } else if (fileType.includes('.pdf')) {
                    linkElement.href = reader.result;
                    linkElement.download = file.name;
                    imageElement.src = '/images/svgiconfile/pdf.svg';
                } else if (fileType.includes('.rar')) {
                    linkElement.href = reader.result;
                    imageElement.src = '/images/svgiconfile/rar.svg';
                } else if (fileType.includes('.zip')) {
                    linkElement.href = reader.result;
                    imageElement.src = '/images/svgiconfile/zip.svg';
                }
                linkElement.appendChild(imageElement);
                divElement.appendChild(linkElement);
                coverElement.appendChild(removeElement);
                removeElement.classList.add('remove-attachment');
                removeElement.textContent = 'حذف';
                removeElement.setAttribute('data-file', file.name);
                coverElement.classList.add('cover');
                divElement.appendChild(coverElement);
                divElement.classList.add('item');
                document.getElementById('attach_container').appendChild(divElement);
            };

            if (file) {
                reader.readAsDataURL(file);
            }
            else {
                $('#filename').empty();
            }
        }
    });

    $('.observer-example').persianDatepicker({
        initialValue: false,
        observer: true,
        format: 'YYYY/MM/DD',
        altField: '.observer-example-alt',
        autoClose: true
    });

});

function updateFileButton(input) {
    var fileName = input.files.length > 0 ? input.files[0].name : 'فایلی انتخاب نشده';
    var button = input.nextElementSibling;
    button.innerHTML = fileName !== 'فایلی انتخاب نشده' ? fileName : 'انتخاب فایل';
}