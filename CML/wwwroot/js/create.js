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

    $('#uploader').change(function () {
        var file = $('#uploader')[0].files[0].name;
        $('#filename').text(file);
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