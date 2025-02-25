function updateDateTime() {
    const now = new Date();
    let options = { year: 'numeric', month: 'numeric', day: 'numeric', hour: 'numeric', minute: 'numeric' };
    document.querySelector('#datetime').textContent = new Intl.DateTimeFormat('fa-IR', options).format(now);
}

setInterval(updateDateTime, 1000);
$(document).ready(function () {
    //$('#myTable thead th').attr('width', '10%');
    //$('#myTable tbody td').attr('width', '10%');
    //$('#myTable tfoot th').attr('width', '10%');

    let table = new DataTable('#myTable', {
        searching: false,
        ordering:false,
        paging: false,
        info: false,
        columnDefs: [
            {
                targets: [8, 11, 12],
                visible: false,
                searchable: false
            }
        ],
        columns: [
            {
                className: 'dt-control',
                orderable: false,
                data: null,
                defaultContent: ''
            },
            { data: 'TypeLetter' },
            { data: 'CreaterLetter' },
            { data: 'Send' },
            { data: 'Receive' },
            { data: 'Letter_Title' },
            { data: 'Letter_Num' },
            { data: 'Persian_Date', name: 'Persian_Date' },
            { data: 'Attach_Name' },
            { data: 'Refrence' },
            { data: 'UserName' },
            { data: 'Description' },
            { data: 'Desc_Assign' },
            { data: 'del_edit' },
        ],
        rowId: 'Letter_Id',
        paging: false,
        autoWidth: false,
        fixedHeader: {
            header: true,
            footer: true
        },
        scrollX: '100%',
        scrollCollapse: false,
        scrollY: '72vh',
        //  order: [[6, 'desc']]
    });
    //$('.dt-search label').text('جستجو');
    //$('.dt-length label').text('تعداد هر صفحه');

    table.on('requestChild', function (e, row) {
        row.child(format(row.data())).show();
    });

    table.on('click', 'tbody td.dt-control', function (e) {
        let tr = e.target.closest('tr');
        let row = table.row(tr);

        if (row.child.isShown()) {
            row.child.hide();
        }
        else {
            row.child(format(row.data())).show();
        }
    });
    $('#typeFilter').on('change', function () {
        var typeFilter = $(this).val();
        $('tbody tr').each(function () {

            var typeColumn = $(this).find('td:eq(1)').text();
            if (typeFilter === '' || typeColumn.includes(typeFilter)) {
                $(this).show();
            } else {
                $(this).hide();
            }
        });
    });

});
function format(d) {
    return (
        '<div class="me-4 ms-4 mt-2 mb-2">' +
        '<div class="content_file">' +
        '<fieldset class="fieldset_file">' +
        ' <legend>مشخصات سند</legend>' +
        '<div id="comment_content">' +
        '<div class="col-md-9">' +
        '<h6 class="title">توضیحات سند:</h6>' +
        '<p>' +
        d.Description +
        '</p>' +
        '</div>' +
        '<div class="col-md-3">' +
        d.Attach_Name +
        '</div>' +
        '</div>' +
        '</fieldset>' +
        '</div>' +
        '<div class="mt-4">' +
        '<fieldset class="fieldset_comment">' +
        '<legend>پاسخ ها</legend>' +
        '<div class="content">' +
        d.Desc_Assign +
        '</div>' +
        '</fieldset>' +
        '</div>' +
        '</div>'
    );
}

function confirmDelete(button) {
    if (confirm('آیا از حذف این نامه مطمئن هستید؟')) {
        var form = button.closest('form');
        form.submit();
    } else {
        event.preventDefault();
    }
}

function convertPersianDateToDateTime(persianDate) {
    let dateParts = persianDate.split('/');
    let year = changePersianNumbersToEnglish(dateParts[0]);
    let month = changePersianNumbersToEnglish(dateParts[1]);
    let day = changePersianNumbersToEnglish(dateParts[2]);
    let dateTime = new Date(year, month - 1, day);
    return dateTime;
}


function changePersianNumbersToEnglish(input) {
    let persian = ['۰', '۱', '۲', '۳', '۴', '۵', '۶', '۷', '۸', '۹'];
    for (let j = 0; j < persian.length; j++) {
        input = input.replace(new RegExp(persian[j], 'g'), j.toString());
    }
    return input;
}
