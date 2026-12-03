window.PharmaStock = {
    showLoader: function () {
        $('#globalLoader').css('display', 'flex');
    },
    hideLoader: function () {
        $('#globalLoader').hide();
    },
    showToast: function (message, variant) {
        const bg = variant === 'error' ? 'text-bg-danger' : (variant === 'info' ? 'text-bg-info' : 'text-bg-success');
        const id = 'toast-' + Date.now();
        const html = `
            <div id="${id}" class="toast align-items-center ${bg} border-0" role="alert">
                <div class="d-flex">
                    <div class="toast-body">${$('<div>').text(message).html()}</div>
                    <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast"></button>
                </div>
            </div>`;
        $('#toastContainer').append(html);
        const toastEl = document.getElementById(id);
        new bootstrap.Toast(toastEl, { delay: 4000 }).show();
    },
    confirmAction: function (title, message, onConfirm) {
        $('#confirmModalTitle').text(title);
        $('#confirmModalBody').text(message);
        const modal = new bootstrap.Modal(document.getElementById('confirmActionModal'));
        $('#confirmModalYesBtn').off('click').on('click', function () {
            modal.hide();
            onConfirm();
        });
        modal.show();
    }
};

$(function () {
    $('#sidebarToggleBtn').on('click', function () {
        $('.pharma-sidebar').toggleClass('show-mobile');
    });

    // Simple client-side table pagination helper for tables marked with data-paginate="true"
    $('table[data-paginate="true"]').each(function () {
        const $table = $(this);
        const pageSize = parseInt($table.data('page-size') || '10', 10);
        const $rows = $table.find('tbody tr');
        if ($rows.length <= pageSize) return;

        const totalPages = Math.ceil($rows.length / pageSize);
        const $pager = $('<nav class="mt-2"><ul class="pagination pagination-sm mb-0"></ul></nav>');
        const $ul = $pager.find('ul');

        function showPage(page) {
            const start = (page - 1) * pageSize;
            $rows.hide().slice(start, start + pageSize).show();
            $ul.find('li').removeClass('active');
            $ul.find(`li[data-page="${page}"]`).addClass('active');
        }

        for (let p = 1; p <= totalPages; p++) {
            const $li = $(`<li class="page-item" data-page="${p}"><a class="page-link" href="#">${p}</a></li>`);
            $li.on('click', function (e) {
                e.preventDefault();
                showPage(p);
            });
            $ul.append($li);
        }

        $table.after($pager);
        showPage(1);
    });
});
