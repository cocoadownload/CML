// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

function updateDateTime() {
    const el = document.querySelector('#datetime');
    if (!el) return;
    const now = new Date();
    const options = {
        year: 'numeric',
        month: 'numeric',
        day: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
        second: '2-digit'
    };
    try {
        el.textContent = new Intl.DateTimeFormat('fa-IR', options).format(now);
    } catch (e) {
        // Fallback for older browsers
        el.textContent = now.toLocaleDateString('fa-IR');
    }
}

// Call immediately on load and then update every second
if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', function () {
        updateDateTime();
        setInterval(updateDateTime, 1000);
    });
} else {
    updateDateTime();
    setInterval(updateDateTime, 1000);
}

$(function () {
    $("#menu-toggle").on("click", function (e) {
        e.preventDefault();
        $(".wrapper").toggleClass("toggled");
    });

    $("#sidebarBackdrop").on("click", function () {
        $(".wrapper").removeClass("toggled");
    });
});

$(document).ready(function () {
    Fancybox.bind('[class="fancybox"]', {
        compact: true,
        contentClick: "iterateZoom",
        Images: {
            Panzoom: {
                maxScale: 7,
            },
        },
        Toolbar: {
            display: {
                left: [
                    "infobar",
                ],
                middle: [],
                right: [
                    "iterateZoom",
                    "rotateCCW",
                    "rotateCW",
                    "flipX",
                    "flipY",
                    "download",
                    "thumbs",
                    "close",
                ],
            }
        }
    });

    // Auto-initialize client-side pagination on any table with class .dynamic-paged-table or #usersHierarchyTable
    if ($('#usersHierarchyTable').length) {
        initDynamicTablePagination('#usersHierarchyTable');
    }
});

function changePageSize(size) {
    const url = new URL(window.location.href);
    url.searchParams.set('pageSize', size);
    url.searchParams.set('pageNumber', '1');
    window.location.href = url.toString();
}

/**
 * سیستم صفحه‌بندی هوشمند جداول بر اساس الزامات سامانه:
 * - پیش‌فرض: ۲۵ ردیف در هر صفحه
 * - اگر ردیف‌ها <= ۲۵: هیچ صفحه‌بندی و کنترلی نمایش داده نمی‌شود.
 * - اگر ردیف‌ها > ۲۵: گزینه‌های مجاز از بین [25, 50, 75, 100] که <= کل تعداد ردیف‌ها باشند و در پایان «همه».
 * - در حالت «همه»: ارتفاع جدول با ارتفاع صفحه هماهنگ می‌شود و صفحه فقط یک اسکرول عمودی دارد.
 */
function initDynamicTablePagination(tableSelector, containerSelector) {
    const $table = $(tableSelector);
    if (!$table.length) return;

    const $container = containerSelector ? $(containerSelector) : $table.closest('.table-responsive');
    const $tbody = $table.find('tbody');
    const $rows = $tbody.find('tr');
    const totalRows = $rows.length;

    // پاکسازی صفحه‌بندی قبلی
    const existingPagination = ($container.length ? $container : $table).next('.dynamic-table-pagination');
    if (existingPagination.length) existingPagination.remove();

    if (totalRows <= 25) {
        $rows.show();
        $container.css({ 'max-height': '', 'overflow-y': 'hidden' });
        return;
    }

    const allowedSizes = [];
    if (totalRows >= 25) allowedSizes.push(25);
    if (totalRows >= 50) allowedSizes.push(50);
    if (totalRows >= 75) allowedSizes.push(75);
    if (totalRows >= 100) allowedSizes.push(100);

    let currentPage = 1;
    let pageSize = 25;

    const paginationHtml = `
        <div class="dynamic-table-pagination d-flex flex-wrap justify-content-between align-items-center mt-3 pt-2 border-top gap-2 px-2">
            <div class="d-flex align-items-center gap-2">
                <span class="text-muted small">تعداد در صفحه:</span>
                <select class="form-select form-select-sm dynamic-page-size-select" style="width: auto;">
                    ${allowedSizes.map(s => `<option value="${s}">${s}</option>`).join('')}
                    <option value="all">همه (${totalRows})</option>
                </select>
                <span class="text-muted small dynamic-info-text ms-2"></span>
            </div>
            <nav aria-label="Table navigation">
                <ul class="pagination pagination-sm mb-0 dynamic-page-buttons"></ul>
            </nav>
        </div>
    `;

    const $pagination = $(paginationHtml);
    if ($container.length) {
        $container.after($pagination);
    } else {
        $table.after($pagination);
    }

    function render() {
        $container.css({
            'max-height': '',
            'overflow-y': 'hidden'
        });

        if (pageSize === 'all') {
            $rows.show();
            $pagination.find('.dynamic-info-text').text(`نمایش همه ${totalRows} ردیف`);
            $pagination.find('.dynamic-page-buttons').empty();
            return;
        }

        const size = parseInt(pageSize, 10);
        const totalPages = Math.ceil(totalRows / size);
        if (currentPage > totalPages) currentPage = totalPages;
        if (currentPage < 1) currentPage = 1;

        const startIdx = (currentPage - 1) * size;
        const endIdx = Math.min(startIdx + size, totalRows);

        $rows.each(function (idx) {
            if (idx >= startIdx && idx < endIdx) {
                $(this).show();
            } else {
                $(this).hide();
            }
        });

        $pagination.find('.dynamic-info-text').text(`نمایش ${startIdx + 1} تا ${endIdx} از ${totalRows} ردیف`);

        const $btnList = $pagination.find('.dynamic-page-buttons');
        $btnList.empty();

        const prevDisabled = currentPage === 1 ? 'disabled' : '';
        $btnList.append(`<li class="page-item ${prevDisabled}"><a class="page-link py-1 px-2" href="#" data-page="${currentPage - 1}"><i class="fa-solid fa-angle-right"></i></a></li>`);

        for (let p = 1; p <= totalPages; p++) {
            if (p === 1 || p === totalPages || (p >= currentPage - 2 && p <= currentPage + 2)) {
                const active = p === currentPage ? 'active' : '';
                $btnList.append(`<li class="page-item ${active}"><a class="page-link py-1 px-2" href="#" data-page="${p}">${p}</a></li>`);
            } else if (p === currentPage - 3 || p === currentPage + 3) {
                $btnList.append(`<li class="page-item disabled"><span class="page-link py-1 px-2">...</span></li>`);
            }
        }

        const nextDisabled = currentPage === totalPages ? 'disabled' : '';
        $btnList.append(`<li class="page-item ${nextDisabled}"><a class="page-link py-1 px-2" href="#" data-page="${currentPage + 1}"><i class="fa-solid fa-angle-left"></i></a></li>`);
    }

    $pagination.on('change', '.dynamic-page-size-select', function () {
        const val = $(this).val();
        pageSize = val === 'all' ? 'all' : parseInt(val, 10);
        currentPage = 1;
        render();
    });

    $pagination.on('click', '.dynamic-page-buttons a', function (e) {
        e.preventDefault();
        const p = parseInt($(this).data('page'), 10);
        if (!isNaN(p) && p >= 1) {
            currentPage = p;
            render();
        }
    });

    render();
}