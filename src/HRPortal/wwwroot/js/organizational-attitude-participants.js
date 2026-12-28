(() => {
    const table = document.querySelector("[data-oa-participants-table]");
    const controls = document.querySelector("[data-oa-participant-controls]");
    if (!table || !controls || !table.tBodies.length) return;

    const body = table.tBodies[0];
    const rows = Array.from(body.querySelectorAll("tr[data-oa-participant-row]"));
    const search = document.getElementById("oaParticipantSearch");
    const pageSizeSelect = document.getElementById("oaParticipantPageSize");
    const previousButton = document.getElementById("oaParticipantPrev");
    const nextButton = document.getElementById("oaParticipantNext");
    const pageInfo = document.getElementById("oaParticipantPageInfo");
    const resultCount = document.getElementById("oaParticipantResultCount");
    const totalBadge = document.getElementById("oa-participants-total");
    const emptyMessage = document.getElementById("oaParticipantEmpty");
    const resetButton = document.getElementById("oaParticipantReset");
    const sourceLabels = { real: "پاسخ کارمند", generated: "تولیدی (آزمایشی)" };

    const state = {
        page: 1,
        pageSize: 10,
        sortKey: "",
        sortDirection: 1
    };

    const normalize = value => String(value ?? "")
        .replace(/[يى]/g, "ی")
        .replace(/ك/g, "ک")
        .replace(/[\u200c\u200f]/g, " ")
        .trim()
        .toLocaleLowerCase("fa");

    const filters = Array.from(controls.querySelectorAll("[data-oa-filter]"));
    const filterKeys = {
        unit: "unit",
        sample: "sample",
        position: "position",
        gender: "gender",
        education: "education",
        source: "source"
    };

    function populateFilter(select) {
        const key = filterKeys[select.dataset.oaFilter];
        if (!key || key === "source") return;
        const values = Array.from(new Set(rows.map(row => row.dataset[key] || "").filter(Boolean)))
            .sort((a, b) => a.localeCompare(b, "fa", { numeric: true, sensitivity: "base" }));
        values.forEach(value => {
            const option = document.createElement("option");
            option.value = value;
            option.textContent = value;
            select.appendChild(option);
        });
    }
    filters.forEach(populateFilter);

    function filteredRows() {
        const query = normalize(search?.value);
        const selected = {};
        filters.forEach(select => {
            if (select.value) selected[filterKeys[select.dataset.oaFilter]] = select.value;
        });

        const result = rows.filter(row => {
            for (const [key, value] of Object.entries(selected)) {
                if ((row.dataset[key] || "") !== value) return false;
            }
            if (query && !normalize(row.textContent).includes(query)) return false;
            return true;
        });

        if (state.sortKey) {
            const key = state.sortKey;
            const numeric = ["age", "service", "total", "average", "percent"].includes(key);
            result.sort((left, right) => {
                const a = left.dataset[key] ?? "";
                const b = right.dataset[key] ?? "";
                if (!a && b) return 1;
                if (a && !b) return -1;
                if (numeric) return (Number(a) - Number(b)) * state.sortDirection;
                return a.localeCompare(b, "fa", { numeric: true, sensitivity: "base" }) * state.sortDirection;
            });
        }
        return result;
    }

    function render() {
        const filtered = filteredRows();
        const total = filtered.length;
        const pageCount = state.pageSize === 0 ? 1 : Math.max(1, Math.ceil(total / state.pageSize));
        state.page = Math.min(Math.max(1, state.page), pageCount);
        const start = state.pageSize === 0 ? 0 : (state.page - 1) * state.pageSize;
        const visible = state.pageSize === 0 ? filtered : filtered.slice(start, start + state.pageSize);

        body.replaceChildren(...visible);
        const end = start + visible.length;
        if (resultCount) {
            resultCount.textContent = total === 0
                ? "هیچ رکوردی یافت نشد."
                : `نمایش ${(start + 1).toLocaleString("fa-IR")} تا ${end.toLocaleString("fa-IR")} از ${total.toLocaleString("fa-IR")} رکورد`;
        }
        if (totalBadge) totalBadge.textContent = `${total.toLocaleString("fa-IR")} از ${rows.length.toLocaleString("fa-IR")} رکورد`;
        if (pageInfo) pageInfo.textContent = `صفحه ${state.page.toLocaleString("fa-IR")} از ${pageCount.toLocaleString("fa-IR")}`;
        if (previousButton) previousButton.disabled = state.page <= 1 || total === 0;
        if (nextButton) nextButton.disabled = state.page >= pageCount || total === 0;
        if (emptyMessage) emptyMessage.hidden = total !== 0;
    }

    search?.addEventListener("input", () => { state.page = 1; render(); });
    filters.forEach(select => select.addEventListener("change", () => { state.page = 1; render(); }));
    pageSizeSelect?.addEventListener("change", () => {
        state.pageSize = Math.max(0, Number(pageSizeSelect.value) || 10);
        state.page = 1;
        render();
    });
    previousButton?.addEventListener("click", () => { state.page--; render(); });
    nextButton?.addEventListener("click", () => { state.page++; render(); });

    table.querySelectorAll("[data-oa-sort]").forEach(button => {
        const activate = () => {
            const key = button.dataset.oaSort;
            if (state.sortKey === key) state.sortDirection *= -1;
            else { state.sortKey = key; state.sortDirection = 1; }
            table.querySelectorAll("[data-oa-sort]").forEach(item => item.removeAttribute("aria-sort"));
            button.setAttribute("aria-sort", state.sortDirection === 1 ? "ascending" : "descending");
            state.page = 1;
            render();
        };
        button.addEventListener("click", activate);
        button.addEventListener("keydown", event => {
            if (event.key === "Enter" || event.key === " ") {
                event.preventDefault();
                activate();
            }
        });
    });

    resetButton?.addEventListener("click", () => {
        if (search) search.value = "";
        filters.forEach(select => { select.value = ""; });
        if (pageSizeSelect) pageSizeSelect.value = "10";
        state.pageSize = 10;
        state.page = 1;
        state.sortKey = "";
        state.sortDirection = 1;
        table.querySelectorAll("[data-oa-sort]").forEach(item => item.removeAttribute("aria-sort"));
        render();
    });

    render();
})();
