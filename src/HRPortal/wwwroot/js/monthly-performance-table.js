/* Module-only search, sorting and optional pagination. This is presentation only;
   all employee scope and authorization rules remain enforced by the server. */
document.querySelectorAll('.mp-filter-table').forEach(table => {
    const container = table.closest('.mp-card') || table.parentElement;
    const input = container?.querySelector('.mp-search');
    let rows = [...table.querySelectorAll('tbody tr')];
    const paginate = table.dataset.mpPaginate === 'true';
    let pageSize = Math.max(1, Number.parseInt(table.dataset.mpPageSize || '10', 10) || 10);
    let currentPage = 0;
    let query = '';

    let pagination = null;
    let pageInfo = null;
    let pageSelect = null;
    let previousButton = null;
    let nextButton = null;

    if (paginate) {
        pagination = document.createElement('div');
        pagination.className = 'mp-pagination';
        pagination.innerHTML = `
            <span class="mp-page-info" aria-live="polite"></span>
            <div class="mp-page-actions">
                <label>تعداد در صفحه
                    <select class="mp-page-size" aria-label="تعداد ردیف در صفحه">
                        <option value="10">۱۰</option>
                        <option value="25">۲۵</option>
                        <option value="50">۵۰</option>
                        <option value="100">۱۰۰</option>
                    </select>
                </label>
                <button type="button" class="btn btn-outline btn-sm mp-page-prev">قبلی</button>
                <span class="mp-page-number"></span>
                <button type="button" class="btn btn-outline btn-sm mp-page-next">بعدی</button>
            </div>`;
        table.parentElement.insertAdjacentElement('afterend', pagination);
        pageInfo = pagination.querySelector('.mp-page-info');
        pageSelect = pagination.querySelector('.mp-page-size');
        previousButton = pagination.querySelector('.mp-page-prev');
        nextButton = pagination.querySelector('.mp-page-next');
        pageSelect.value = String(pageSize);
        pageSelect.addEventListener('change', () => {
            pageSize = Math.max(1, Number.parseInt(pageSelect.value, 10) || 10);
            currentPage = 0;
            render();
        });
        previousButton.addEventListener('click', () => {
            currentPage = Math.max(0, currentPage - 1);
            render();
        });
        nextButton.addEventListener('click', () => {
            currentPage += 1;
            render();
        });
    }

    const normalizeDigits = value => value
        .replace(/[۰-۹]/g, digit => String('۰۱۲۳۴۵۶۷۸۹'.indexOf(digit)))
        .replace(/[٠-٩]/g, digit => String('٠١٢٣٤٥٦٧٨٩'.indexOf(digit)));

    const render = () => {
        const filtered = rows.filter(row =>
            row.textContent.toLocaleLowerCase('fa').includes(query)
        );
        const pageCount = paginate ? Math.max(1, Math.ceil(filtered.length / pageSize)) : 1;
        currentPage = Math.min(currentPage, pageCount - 1);
        const first = paginate ? currentPage * pageSize : 0;
        const last = paginate ? first + pageSize : filtered.length;
        const visible = new Set(filtered.slice(first, last));

        rows.forEach(row => { row.hidden = !visible.has(row); });

        if (paginate && pagination) {
            const start = filtered.length === 0 ? 0 : first + 1;
            const end = Math.min(last, filtered.length);
            pageInfo.textContent = `نمایش ${start} تا ${end} از ${filtered.length} نفر`;
            pagination.querySelector('.mp-page-number').textContent = `صفحه ${currentPage + 1} از ${pageCount}`;
            previousButton.disabled = currentPage <= 0;
            nextButton.disabled = currentPage >= pageCount - 1;
        }
    };

    if (input) input.addEventListener('input', () => {
        query = input.value.trim().toLocaleLowerCase('fa');
        currentPage = 0;
        render();
    });

    table.querySelectorAll('thead th').forEach((th, column) => {
        th.tabIndex = 0;
        th.title = 'مرتب‌سازی بر اساس این ستون';
        let ascending = true;
        const sort = () => {
            rows.sort((a, b) => {
                const left = normalizeDigits(a.cells[column]?.textContent.trim() || '');
                const right = normalizeDigits(b.cells[column]?.textContent.trim() || '');
                const clean = value => value.replace(/[٬,٫٪%\s]/g, match => match === '٫' ? '.' : '');
                const numberA = Number(clean(left));
                const numberB = Number(clean(right));
                const result = left && right && Number.isFinite(numberA) && Number.isFinite(numberB)
                    ? numberA - numberB
                    : left.localeCompare(right, 'fa', { numeric: true, sensitivity: 'base' });
                return ascending ? result : -result;
            });
            rows.forEach(row => table.tBodies[0].appendChild(row));
            ascending = !ascending;
            currentPage = 0;
            render();
        };
        th.addEventListener('click', sort);
        th.addEventListener('keydown', e => {
            if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault();
                sort();
            }
        });
    });

    if (paginate) render();
});
