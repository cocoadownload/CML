var filesArray = [];
function updateDateTime() {
    const now = new Date();
    let options = { year: 'numeric', month: 'numeric', day: 'numeric', hour: 'numeric', minute: 'numeric' };
    document.querySelector('#datetime').textContent = new Intl.DateTimeFormat('fa-IR', options).format(now);
}

setInterval(updateDateTime, 1000);
$(document).ready(function () {
    $("#Mention_id").chosen();
    //$('#typeSelect').change(function () {
    //    var selectedType = $('#typeSelect').val();
    //    if (selectedType === "2") {
    //        $('#sendReceiveOptions').show();
    //        $('#receiverInput').hide();
    //        $('#senderInput').hide();
    //    } else {
    //        $('#Receiver').val("");
    //        $('#Sender').val("");
    //        $('#sendReceiveOptions').val("");
    //        $('#sendReceiveOptions').hide();
    //        $('#receiverInput').hide();
    //        $('#senderInput').hide();
    //    }
    //});

    $('#ReceiverOrSender').change(function () {
         var selectedType = $('#ReceiverOrSender').val();
        if (selectedType === "Receiver") {
            $('#receiverInput').show();
            $('#Sender').val("");
        $('#senderInput').hide();
        } else if (selectedType === "Sender") {
            $('#senderInput').show();
            $('#Receiver').val("");
            $('#receiverInput').hide();
        } else {
            $('#Receiver').val("");
            $('#Sender').val("");
            $('#receiverInput').hide();
            $('#senderInput').hide();
        }
    });

    $('#btn-upload').click(function () {
        $('#uploader').click();
    })

    $('#uploader').change(function () {
    var files = this.files;
   
    for (var i = 0; i < files.length; i++) {
        (function (file) {
            var fileType = file.name;
            var reader = new FileReader();

            reader.onloadend = function () {
                var imageElement = document.createElement('img');
                var linkElement = document.createElement('a');
                var divElement = document.createElement('div');
                var coverElement = document.createElement('div');
                var newElement = document.createElement('div');
                var removeElement = document.createElement('button');
                if (fileType.includes('.jpg')) {
                    linkElement.href = reader.result;
                    linkElement.classList.add('fancybox');
                    linkElement.setAttribute('data-fancybox', 'gallery');
                    imageElement.src = '/images/svgiconfile/jpg.svg';
                } else if (fileType.includes('.xlsx')) {
                    linkElement.href = reader.result;
                    imageElement.src = '/images/svgiconfile/xlsx.svg';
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
                else {
                    linkElement.href = reader.result;
                    imageElement.src = '/images/svgiconfile/doc.svg';
                }
                linkElement.appendChild(imageElement);
                divElement.appendChild(linkElement);
                coverElement.appendChild(removeElement);
                removeElement.classList.add('remove-attachment1');
                removeElement.textContent = 'حذف';
                removeElement.setAttribute('data-file', file.name);
                coverElement.classList.add('cover');
                divElement.appendChild(coverElement);
                divElement.classList.add('item');
                newElement.classList.add('new_attach');
                newElement.appendChild(divElement);
                filesArray.push(file);
                document.getElementById('attach_container').appendChild(newElement);
            };

            if (file) {
                reader.readAsDataURL(file);
            }
            else {
                $('#filename').empty();
            }
        })(files[i]);

        }
    });

    $(document).on('click', '.remove-attachment1', function () {
         var fileName = $(this).data('file');
         var itemToRemove = $(this).closest('.item');
        filesArray = filesArray.filter(function (file) {
            return file.name !== fileName;
        });
        itemToRemove.remove();
    });
    //$('.observer-example').persianDatepicker({ format: 'L', observer: true, minDate: String(calMinDate), initialValueType: 'persian', calendar: { 'persian': { locale: 'fa', showHint: false, leapYearMode: 'astronomical' }, 'gregorian': { 'locale': 'fa', 'showHint': false } }, toolbox: { enabled: true, submitButton: { enabled: true, text: { fa: 'انتخاب' } }, todayButton: { enabled: false, }, calendarSwitch: { enabled: false, } } })

    $('.observer-example').persianDatepicker({
        initialValue: false,
        observer: true,
        format: 'YYYY/MM/DD',
        altField: '.observer-example-alt',
        autoClose: true,
        calendar: {
            persian: {
                leapYearMode: "astronomical"
            }
        }
    });
});

function updateFileButton(input) {
    var fileName = input.files.length > 0 ? input.files[0].name : 'فایلی انتخاب نشده';
    var button = input.nextElementSibling;
    button.innerHTML = fileName !== 'فایلی انتخاب نشده' ? fileName : 'انتخاب فایل';
}

function AddAttach() {
        //var selectedType = $('#typeSelect').val();
        //if (selectedType != "2") {
        //    $('#ReceiverOrSender').val("");
        //    $('#receiverInput').val("");
        //    $('#senderInput').val("");
        //}
        var input = document.getElementById('uploader');
        var files = input.files;
        var newFileList = new DataTransfer();
        filesArray.forEach(function (file) {
            newFileList.items.add(file);
                });
        input.files = newFileList.files;
    }
