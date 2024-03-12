$(document).ready(function () {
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