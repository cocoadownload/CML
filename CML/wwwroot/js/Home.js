let dtAttachIndex = -1;
let dtDescIndex = -1;
let dtRespIndex = -1;

$(document).ready(function () {
    if ($.fn.dataTable) {
        $.fn.dataTable.ext.errMode = 'console';
    }

    let $table = $('#myTable');
    if (!$table.length) return;

    let hiddenCols = [];
    let dtControlIndex = -1;
    let typeColumnIndex = 1;

    $table.find('thead th').each(function (index) {
        let text = $(this).text().trim();
        if ($(this).find('#selectAllCheckbox').length > 0) {
            // Checkbox column, not dt-control
        } else if (text === '' && dtControlIndex === -1) {
            dtControlIndex = index;
        } else if (text === 'نوع سند') {
            typeColumnIndex = index;
        } else if (text === 'فایل پیوست') {
            hiddenCols.push(index);
            dtAttachIndex = index;
        } else if (text === 'توضیحات') {
            hiddenCols.push(index);
            dtDescIndex = index;
        } else if (text === 'پاسخ') {
            hiddenCols.push(index);
            dtRespIndex = index;
        }
    });

    let columnDefs = [];
    if (hiddenCols.length > 0) {
        columnDefs.push({
            targets: hiddenCols,
            visible: false,
            searchable: false
        });
    }
    if (dtControlIndex !== -1) {
        columnDefs.push({
            targets: dtControlIndex,
            className: 'dt-control',
            orderable: false
        });
    }

    let table = new DataTable('#myTable', {
        searching: false,
        ordering: false,
        paging: false,
        info: false,
        columnDefs: columnDefs,
        autoWidth: false,
        scrollX: '100%'
    });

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
            var typeColumn = $(this).find('td:eq(' + typeColumnIndex + ')').text();
            if (typeFilter === '' || typeColumn.includes(typeFilter)) {
                $(this).show();
            } else {
                $(this).hide();
            }
        });
    });

    if ($('#exampleModal .observer-example').length && $.fn.persianDatepicker) {
        $('#exampleModal .observer-example').persianDatepicker({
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
    }

});

function format(d) {
    let desc = '';
    let attach = '';
    let descAssign = '';

    if (Array.isArray(d)) {
        if (dtDescIndex !== -1 && d[dtDescIndex]) desc = d[dtDescIndex];
        if (dtAttachIndex !== -1 && d[dtAttachIndex]) attach = d[dtAttachIndex];
        if (dtRespIndex !== -1 && d[dtRespIndex]) descAssign = d[dtRespIndex];
    } else if (d) {
        desc = d.Description || '';
        attach = d.Attach_Name || '';
        descAssign = d.Desc_Assign || '';
    }

    const descHtml = desc && desc.trim() !== ''
        ? '<p class="mb-0 text-secondary" style="line-height: 1.75; white-space: pre-wrap;">' + desc + '</p>'
        : '<span class="text-muted small">توضیحاتی برای این سند ثبت نشده است.</span>';

    const attachHtml = attach && attach.trim() !== ''
        ? attach
        : '<span class="text-muted small">فایل پیوستی وجود ندارد.</span>';

    const respHtml = descAssign && descAssign.trim() !== ''
        ? '<div class="content">' + descAssign + '</div>'
        : '<span class="text-muted small">هنوز پاسخی ثبت نشده است.</span>';

    return (
        '<div class="child-detail-card">' +
            '<div class="row g-3 align-items-start">' +
                '<div class="col-lg-8">' +
                    '<div class="fieldset_file m-0 h-100">' +
                        '<div class="child-detail-section-title">' +
                            '<i class="fa-duotone fa-file-lines"></i>' +
                            '<span>توضیحات سند</span>' +
                        '</div>' +
                        descHtml +
                    '</div>' +
                '</div>' +
                '<div class="col-lg-4">' +
                    '<div class="fieldset_file m-0 h-100">' +
                        '<div class="child-detail-section-title">' +
                            '<i class="fa-duotone fa-paperclip"></i>' +
                            '<span>فایل‌های پیوست</span>' +
                        '</div>' +
                        attachHtml +
                    '</div>' +
                '</div>' +
                '<div class="col-12">' +
                    '<div class="fieldset_comment m-0">' +
                        '<div class="child-detail-section-title">' +
                            '<i class="fa-duotone fa-comments"></i>' +
                            '<span>پاسخ‌ها و پیگیری‌ها</span>' +
                        '</div>' +
                        respHtml +
                    '</div>' +
                '</div>' +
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
