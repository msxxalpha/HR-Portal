(() => {
    const normalizeDigits = value => String(value ?? "")
        .replace(/[۰-۹]/g, d => String("۰۱۲۳۴۵۶۷۸۹".indexOf(d)))
        .replace(/[٠-٩]/g, d => String("٠١٢٣٤٥٦٧٨٩".indexOf(d)));

    const normalizedText = value => normalizeDigits(value)
        .toLocaleLowerCase("fa")
        .trim();

    const normalizedNumber = value => normalizeDigits(value)
        .replace(/[٬,٪%]/g, "")
        .replace(/\s/g, "");

    const collator = new Intl.Collator("fa", {
        numeric: true,
        sensitivity: "base"
    });

    const searchableSelectStates = new WeakMap();

    function refreshSearchableSelect(select) {
        const state = searchableSelectStates.get(select);
        if (!state) return;

        const query = normalizedText(state.search.value);
        state.search.disabled = select.disabled;

        for (const option of select.options) {
            const hiddenByPeriod = option.dataset.qaPeriodHidden === "true";
            const matches = !query || !option.value ||
                option.value === select.value ||
                normalizedText(option.textContent).includes(query);
            option.hidden = hiddenByPeriod || !matches;
        }
    }

    function enhanceSearchableSelect(select) {
        if (!select || select.multiple ||
            select.matches("[data-qa-filter], .qa-page-size, [data-no-search]") ||
            select.closest(".qa-select-searchable")) return;

        const hasDedicatedSearch = select.id &&
            [...document.querySelectorAll("[data-qa-select-search]")]
                .some(search => search.dataset.target === select.id);
        if (hasDedicatedSearch) return;

        const optionCount = [...select.options].filter(option => option.value).length;
        if (optionCount < 10) return;

        const wrapper = document.createElement("div");
        wrapper.className = "qa-select-searchable";

        const search = document.createElement("input");
        search.type = "search";
        search.className = "qa-select-search-input";
        search.placeholder = "جست‌وجو در " + optionCount + " گزینه...";
        search.autocomplete = "off";
        search.setAttribute("aria-label", "جست‌وجو و فیلتر گزینه‌های فهرست");

        select.parentNode.insertBefore(wrapper, select);
        wrapper.append(search, select);

        searchableSelectStates.set(select, { search });
        search.addEventListener("input", () => refreshSearchableSelect(select));
        select.addEventListener("change", () => {
            search.value = "";
            refreshSearchableSelect(select);
        });
        refreshSearchableSelect(select);
    }

    document.querySelectorAll(".qa select").forEach(enhanceSearchableSelect);

    document.querySelectorAll("[data-qa-grid]").forEach(table => {
        const card = table.closest(".qa-card") || table.parentElement;
        const search = card?.querySelector(".qa-search");
        const filters = [...(card?.querySelectorAll("[data-qa-filter]") || [])];
        const pageSizeSelect = card?.querySelector(".qa-page-size");
        let footer = card?.querySelector(".qa-grid-footer");

        if (!footer) {
            footer = document.createElement("div");
            footer.className = "qa-grid-footer";
            table.parentElement.insertAdjacentElement("afterend", footer);
        }

        let rows = [...table.querySelectorAll("tbody tr")];
        let query = "";
        let page = 0;
        let pageSize = Math.max(
            1,
            Number.parseInt(pageSizeSelect?.value || table.dataset.pageSize || "10", 10) || 10
        );
        let sortColumn = -1;
        let ascending = true;

        function cellValue(cell) {
            if (!cell) return "";
            if (cell.dataset.sort) return cell.dataset.sort;

            const select = cell.querySelector("select");
            if (select) return select.selectedOptions[0]?.textContent?.trim() || "";

            const input = cell.querySelector("input, textarea");
            if (input) return input.value || "";

            return cell.textContent?.trim() || "";
        }

        function rowValue(row, column) {
            return cellValue(row.cells[column]);
        }

        function rowSearchText(row) {
            return [...row.cells].map(cellValue).join(" ");
        }

        function sortRows() {
            if (sortColumn < 0) return;

            rows.sort((a, b) => {
                const leftRaw = rowValue(a, sortColumn);
                const rightRaw = rowValue(b, sortColumn);
                const left = normalizedNumber(leftRaw);
                const right = normalizedNumber(rightRaw);
                const leftNumber = Number(left);
                const rightNumber = Number(right);
                const numeric = left !== "" && right !== "" &&
                    Number.isFinite(leftNumber) && Number.isFinite(rightNumber);

                const result = numeric
                    ? leftNumber - rightNumber
                    : collator.compare(normalizedText(leftRaw), normalizedText(rightRaw));

                return ascending ? result : -result;
            });

            rows.forEach(row => table.tBodies[0].appendChild(row));
        }

        function render() {
            rows = [...table.querySelectorAll("tbody tr")];

            const filtered = rows.filter(row => {
                if (!normalizedText(row.textContent).includes(query)) return false;
                return filters.every(filter => {
                    const selected = normalizedText(filter.value);
                    if (!selected) return true;
                    const column = Number.parseInt(filter.dataset.column || "-1", 10);
                    if (column < 0) return true;
                    return normalizedText(cellValue(row.cells[column])).includes(selected);
                });
            });

            const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
            page = Math.min(page, totalPages - 1);

            const start = page * pageSize;
            const visible = new Set(filtered.slice(start, start + pageSize));
            rows.forEach(row => { row.hidden = !visible.has(row); });

            footer.innerHTML = "";

            const summary = document.createElement("span");
            summary.className = "qa-page-summary";
            summary.textContent =
                "نمایش " + (filtered.length ? start + 1 : 0) +
                " تا " + Math.min(start + pageSize, filtered.length) +
                " از " + filtered.length + " ردیف";

            const actions = document.createElement("div");
            actions.className = "qa-page-actions";

            const info = document.createElement("span");
            info.textContent = "صفحه " + (page + 1) + " از " + totalPages;

            const previous = document.createElement("button");
            previous.type = "button";
            previous.className = "qa-btn qa-btn-small qa-btn-outline";
            previous.textContent = "قبلی";
            previous.disabled = page === 0;
            previous.addEventListener("click", () => {
                page = Math.max(0, page - 1);
                render();
            });

            const next = document.createElement("button");
            next.type = "button";
            next.className = "qa-btn qa-btn-small qa-btn-outline";
            next.textContent = "بعدی";
            next.disabled = page >= totalPages - 1;
            next.addEventListener("click", () => {
                page = Math.min(totalPages - 1, page + 1);
                render();
            });

            actions.append(previous, info, next);
            footer.append(summary, actions);
        }

        search?.addEventListener("input", () => {
            query = normalizedText(search.value);
            page = 0;
            render();
        });

        filters.forEach(filter => filter.addEventListener("change", () => {
            page = 0;
            render();
        }));

        pageSizeSelect?.addEventListener("change", () => {
            pageSize = Math.max(1, Number.parseInt(pageSizeSelect.value, 10) || 10);
            page = 0;
            render();
        });

        table.querySelectorAll("thead th").forEach((header, index) => {
            header.tabIndex = 0;
            header.title = "برای مرتب‌سازی کلیک کنید";

            const doSort = () => {
                if (sortColumn === index) {
                    ascending = !ascending;
                } else {
                    sortColumn = index;
                    ascending = true;
                }

                sortRows();
                page = 0;
                render();
            };

            header.addEventListener("click", doSort);
            header.addEventListener("keydown", event => {
                if (event.key === "Enter" || event.key === " ") {
                    event.preventDefault();
                    doSort();
                }
            });
        });

        render();
    });

    document.querySelectorAll("[data-qa-select-search]").forEach(search => {
        const target = document.getElementById(search.dataset.target || "");
        if (!target) return;

        const options = [...target.options];
        search.addEventListener("input", () => {
            const query = normalizedText(search.value);

            for (const option of options) {
                if (!option.value) {
                    option.hidden = false;
                    continue;
                }

                option.hidden = query.length > 0 &&
                    !normalizedText(option.textContent).includes(query);
            }

            if (target.selectedOptions[0]?.hidden) {
                target.value = "";
            }
        });
    });

    const periodSelect = document.getElementById("qa-period");
    const processSelect = document.getElementById("qa-process");

    if (periodSelect && processSelect) {
        const processOptions = [...processSelect.options].slice(1);

        const applyPeriod = () => {
            const periodId = periodSelect.value;
            processSelect.value = "";
            processSelect.disabled = !periodId;

            for (const option of processOptions) {
                option.dataset.qaPeriodHidden = String(!periodId || option.dataset.periodId !== periodId);
            }
            refreshSearchableSelect(processSelect);

            const placeholder = processSelect.options[0];
            if (placeholder) {
                placeholder.textContent = periodId
                    ? "انتخاب فرایند تخصیص‌یافته"
                    : "ابتدا دوره ممیزی را انتخاب کنید";
            }
        };

        periodSelect.addEventListener("change", applyPeriod);
        applyPeriod();
    }

    const sourceSelect = document.getElementById("qa-requirement-source");
    const clauseBox = document.getElementById("qa-clause-box");
    const externalBox = document.getElementById("qa-external-reference-box");
    const referenceSelect = document.getElementById("qa-reference");
    const clauseSelect = document.getElementById("qa-clause");

    function toggleRequirementSource() {
        const standard = !sourceSelect || sourceSelect.value === "Standard";

        if (clauseBox) clauseBox.hidden = !standard;
        if (externalBox) externalBox.hidden = standard;
        if (clauseSelect) clauseSelect.required = standard;
        if (referenceSelect) referenceSelect.required = standard;

        const externalInput = externalBox?.querySelector("input");
        if (externalInput) externalInput.required = !standard;
    }

    sourceSelect?.addEventListener("change", toggleRequirementSource);
    toggleRequirementSource();

    async function loadClauses() {
        if (!referenceSelect || !clauseSelect) return;

        const referenceId = referenceSelect.value;
        const api = clauseSelect.dataset.clauseApi;
        const selected = clauseSelect.dataset.selected || "";

        clauseSelect.innerHTML =
            '<option value="">در حال دریافت فهرست بندها...</option>';
        clauseSelect.disabled = true;

        if (!referenceId || !api) {
            clauseSelect.innerHTML =
                '<option value="">ابتدا مرجع استاندارد را انتخاب کنید</option>';
            clauseSelect.disabled = false;
            return;
        }

        try {
            const response = await fetch(
                api + "?referenceId=" + encodeURIComponent(referenceId),
                {
                    credentials: "same-origin",
                    headers: { "Accept": "application/json" }
                }
            );

            if (!response.ok) throw new Error("Clause list unavailable");

            const items = await response.json();
            clauseSelect.innerHTML =
                '<option value="">انتخاب شماره بند استاندارد</option>';

            for (const item of items) {
                const option = document.createElement("option");
                option.value = item.id;
                option.textContent = item.clauseCode + " — " + (item.title || "");
                option.selected = String(item.id) === selected;
                clauseSelect.appendChild(option);
            }

            clauseSelect.disabled = false;
            enhanceSearchableSelect(clauseSelect);
            refreshSearchableSelect(clauseSelect);
        } catch {
            clauseSelect.innerHTML =
                '<option value="">دریافت فهرست بندها ناموفق بود؛ صفحه را تازه‌سازی کنید</option>';
            clauseSelect.disabled = false;
            enhanceSearchableSelect(clauseSelect);
            refreshSearchableSelect(clauseSelect);
        }
    }

    referenceSelect?.addEventListener("change", () => {
        if (clauseSelect) clauseSelect.dataset.selected = "";
        void loadClauses();
    });

    if (referenceSelect?.value && clauseSelect && clauseSelect.options.length <= 1) {
        void loadClauses();
    }

    const examplesRoot = document.querySelector("[data-qa-examples]");
    if (examplesRoot) {
        const exampleRows = examplesRoot.querySelector("[data-qa-example-rows]");
        const exampleList = examplesRoot.querySelector("#qa-example-options");
        const addExampleButton = examplesRoot.querySelector("[data-qa-add-example]");
        const suggestionsUrl = examplesRoot.dataset.suggestionsUrl;
        let exampleSearchTimer = 0;
        let exampleSearchController = null;

        const addExampleRow = (value = "") => {
            const row = document.createElement("div");
            row.className = "qa-example-row";

            const input = document.createElement("input");
            input.type = "text";
            input.name = "exampleTitles";
            input.maxLength = 300;
            input.setAttribute("list", "qa-example-options");
            input.autocomplete = "off";
            input.placeholder = "عنوان مصداق عدم انطباق";
            input.value = value;

            const remove = document.createElement("button");
            remove.type = "button";
            remove.className = "qa-btn qa-btn-small qa-btn-outline";
            remove.dataset.qaRemoveExample = "";
            remove.textContent = "حذف ردیف";

            row.append(input, remove);
            exampleRows.appendChild(row);
            input.focus();
        };

        addExampleButton?.addEventListener("click", () => addExampleRow());

        exampleRows?.addEventListener("click", event => {
            const remove = event.target.closest("[data-qa-remove-example]");
            if (!remove) return;

            const row = remove.closest(".qa-example-row");
            if (!row) return;
            if (exampleRows.querySelectorAll(".qa-example-row").length <= 1) {
                const input = row.querySelector('input[name="exampleTitles"]');
                if (input) input.value = "";
                return;
            }
            row.remove();
        });

        exampleRows?.addEventListener("input", event => {
            const input = event.target.closest('input[name="exampleTitles"]');
            if (!input || !suggestionsUrl || !exampleList) return;

            const term = input.value.trim();
            window.clearTimeout(exampleSearchTimer);
            if (exampleSearchController) exampleSearchController.abort();
            if (term.length < 2) return;

            exampleSearchTimer = window.setTimeout(async () => {
                const controller = new AbortController();
                exampleSearchController = controller;
                try {
                    const response = await fetch(
                        suggestionsUrl + "?term=" + encodeURIComponent(term),
                        {
                            credentials: "same-origin",
                            headers: { "Accept": "application/json" },
                            signal: controller.signal
                        }
                    );
                    if (!response.ok) return;
                    const suggestions = await response.json();
                    if (input.value.trim() !== term || !Array.isArray(suggestions)) return;

                    exampleList.replaceChildren();
                    for (const title of suggestions) {
                        const option = document.createElement("option");
                        option.value = title;
                        exampleList.appendChild(option);
                    }
                } catch (error) {
                    if (error.name !== "AbortError") {
                        console.warn("Unable to load previous nonconformity examples.", error);
                    }
                }
            }, 180);
        });
    }

})();