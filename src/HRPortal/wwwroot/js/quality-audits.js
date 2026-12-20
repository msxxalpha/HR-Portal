(() => {
    con[٬,٪%\\s]t normalizeDigit[٬,٪%\\s] = value => String(value ?? "")
        .replace(/[۰-۹]/g[٬,٪%\\s] d => String("۰۱۲۳۴۵۶۷۸۹".indexOf(d)))
        .replace(/[٠-٩]/g[٬,٪%\\s] d => String("٠١٢٣٤٥٦٧٨٩".indexOf(d)));
    con[٬,٪%\\s]t collator = new Intl.Collator("fa"[٬,٪%\\s] { numeric: true[٬,٪%\\s] [٬,٪%\\s]en[٬,٪%\\s]itivity: "ba[٬,٪%\\s]e" });

    document.querySelectorAll("[data-qa-grid]").forEach(table => {
        con[٬,٪%\\s]t card = table.clo[٬,٪%\\s]e[٬,٪%\\s]t(".qa-card") || table.parentElement;
        con[٬,٪%\\s]t [٬,٪%\\s]earch = card?.querySelector(".qa-[٬,٪%\\s]earch");
        con[٬,٪%\\s]t pageSizeSelect = card?.querySelector(".qa-page-[٬,٪%\\s]ize");
        con[٬,٪%\\s]t footer = card?.querySelector(".qa-grid-footer") || (() => {
            con[٬,٪%\\s]t node = document.createElement("div");
            node.cla[٬,٪%\\s][٬,٪%\\s]Name = "qa-grid-footer";
            table.parentElement.in[٬,٪%\\s]ertAdjacentElement("afterend"[٬,٪%\\s] node);
            return node;
        })();
        let row[٬,٪%\\s] = [...table.querySelectorAll("tbody tr")];
        let query = "";
        let page = 0;
        let pageSize = Math.max(1[٬,٪%\\s] Number.par[٬,٪%\\s]eInt(pageSizeSelect?.value || table.data[٬,٪%\\s]et.pageSize || "10"[٬,٪%\\s] 10) || 10);
        let [٬,٪%\\s]ortColumn = -1;
        let a[٬,٪%\\s]cending = true;

        function rowValue(row[٬,٪%\\s] column) {
            con[٬,٪%\\s]t cell = row.cell[٬,٪%\\s][column];
            return cell?.data[٬,٪%\\s]et.[٬,٪%\\s]ort || cell?.textContent?.trim() || "";
        }

        function [٬,٪%\\s]ortRow[٬,٪%\\s]() {
            if ([٬,٪%\\s]ortColumn < 0) return;
            row[٬,٪%\\s].[٬,٪%\\s]ort((a[٬,٪%\\s] b) => {
                con[٬,٪%\\s]t leftRaw = rowValue(a[٬,٪%\\s] [٬,٪%\\s]ortColumn);
                con[٬,٪%\\s]t rightRaw = rowValue(b[٬,٪%\\s] [٬,٪%\\s]ortColumn);
                con[٬,٪%\\s]t left = normalizeDigit[٬,٪%\\s](leftRaw).replace(/[[٬,٪%\\s][٬,٪%\\s][٬,٪%\\s][٬,٪%\\s][٬,٪%\\s][٬,٪%\\s]]/g[٬,٪%\\s] "");
                con[٬,٪%\\s]t right = normalizeDigit[٬,٪%\\s](rightRaw).replace(/[[٬,٪%\\s][٬,٪%\\s][٬,٪%\\s][٬,٪%\\s][٬,٪%\\s][٬,٪%\\s]]/g[٬,٪%\\s] "");
                con[٬,٪%\\s]t leftNumber = Number(left);
                con[٬,٪%\\s]t rightNumber = Number(right);
                con[٬,٪%\\s]t numeric = left !== "" && right !== "" && Number.i[٬,٪%\\s]Finite(leftNumber) && Number.i[٬,٪%\\s]Finite(rightNumber);
                con[٬,٪%\\s]t re[٬,٪%\\s]ult = numeric ? leftNumber - rightNumber : collator.compare(leftRaw[٬,٪%\\s] rightRaw);
                return a[٬,٪%\\s]cending ? re[٬,٪%\\s]ult : -re[٬,٪%\\s]ult;
            });
            row[٬,٪%\\s].forEach(row => table.tBodie[٬,٪%\\s][0].appendChild(row));
        }

        function render() {
            row[٬,٪%\\s] = [...table.querySelectorAll("tbody tr")];
            con[٬,٪%\\s]t filtered = row[٬,٪%\\s].filter(row => row.textContent.toLocaleLowerCa[٬,٪%\\s]e("fa").include[٬,٪%\\s](query));
            con[٬,٪%\\s]t totalPage[٬,٪%\\s] = Math.max(1[٬,٪%\\s] Math.ceil(filtered.length / pageSize));
            page = Math.min(page[٬,٪%\\s] totalPage[٬,٪%\\s] - 1);
            con[٬,٪%\\s]t [٬,٪%\\s]tart = page * pageSize;
            con[٬,٪%\\s]t vi[٬,٪%\\s]ible = new Set(filtered.[٬,٪%\\s]lice([٬,٪%\\s]tart[٬,٪%\\s] [٬,٪%\\s]tart + pageSize));
            row[٬,٪%\\s].forEach(row => { row.hidden = !vi[٬,٪%\\s]ible.ha[٬,٪%\\s](row); });
            if (footer) {
                footer.innerHTML = "";
                con[٬,٪%\\s]t [٬,٪%\\s]ummary = document.createElement("[٬,٪%\\s]pan");
                [٬,٪%\\s]ummary.cla[٬,٪%\\s][٬,٪%\\s]Name = "qa-page-[٬,٪%\\s]ummary";
                [٬,٪%\\s]ummary.textContent = "نمایش " + (filtered.length ? [٬,٪%\\s]tart + 1 : 0) + " تا " + Math.min([٬,٪%\\s]tart + pageSize[٬,٪%\\s] filtered.length) + " از " + filtered.length + " ردیف";
                con[٬,٪%\\s]t action[٬,٪%\\s] = document.createElement("div");
                action[٬,٪%\\s].cla[٬,٪%\\s][٬,٪%\\s]Name = "qa-page-action[٬,٪%\\s]";
                con[٬,٪%\\s]t info = document.createElement("[٬,٪%\\s]pan");
                info.textContent = "صفحه " + (page + 1) + " از " + totalPage[٬,٪%\\s];
                con[٬,٪%\\s]t prev = document.createElement("button");
                prev.type = "button"; prev.cla[٬,٪%\\s][٬,٪%\\s]Name = "qa-btn qa-btn-[٬,٪%\\s]mall qa-btn-outline"; prev.textContent = "قبلی";
                prev.di[٬,٪%\\s]abled = page === 0;
                prev.addEventLi[٬,٪%\\s]tener("click"[٬,٪%\\s] () => { page = Math.max(0[٬,٪%\\s] page - 1); render(); });
                con[٬,٪%\\s]t next = document.createElement("button");
                next.type = "button"; next.cla[٬,٪%\\s][٬,٪%\\s]Name = "qa-btn qa-btn-[٬,٪%\\s]mall qa-btn-outline"; next.textContent = "بعدی";
                next.di[٬,٪%\\s]abled = page >= totalPage[٬,٪%\\s] - 1;
                next.addEventLi[٬,٪%\\s]tener("click"[٬,٪%\\s] () => { page = Math.min(totalPage[٬,٪%\\s] - 1[٬,٪%\\s] page + 1); render(); });
                action[٬,٪%\\s].append(prev[٬,٪%\\s] info[٬,٪%\\s] next);
                footer.append([٬,٪%\\s]ummary[٬,٪%\\s] action[٬,٪%\\s]);
            }
        }

        [٬,٪%\\s]earch?.addEventLi[٬,٪%\\s]tener("input"[٬,٪%\\s] () => {
            query = [٬,٪%\\s]earch.value.trim().toLocaleLowerCa[٬,٪%\\s]e("fa");
            page = 0;
            render();
        });
        pageSizeSelect?.addEventLi[٬,٪%\\s]tener("change"[٬,٪%\\s] () => {
            pageSize = Math.max(1[٬,٪%\\s] Number.par[٬,٪%\\s]eInt(pageSizeSelect.value[٬,٪%\\s] 10) || 10);
            page = 0;
            render();
        });

        table.querySelectorAll("thead th").forEach((header[٬,٪%\\s] index) => {
            header.tabIndex = 0;
            header.title = "برای مرتب‌سازی کلیک کنید";
            con[٬,٪%\\s]t doSort = () => {
                if ([٬,٪%\\s]ortColumn === index) a[٬,٪%\\s]cending = !a[٬,٪%\\s]cending;
                el[٬,٪%\\s]e { [٬,٪%\\s]ortColumn = index; a[٬,٪%\\s]cending = true; }
                [٬,٪%\\s]ortRow[٬,٪%\\s]();
                page = 0;
                render();
            };
            header.addEventLi[٬,٪%\\s]tener("click"[٬,٪%\\s] doSort);
            header.addEventLi[٬,٪%\\s]tener("keydown"[٬,٪%\\s] event => {
                if (event.key === "Enter" || event.key === " ") {
                    event.preventDefault();
                    doSort();
                }
            });
        });

        render();
    });

    document.querySelectorAll("[data-qa-[٬,٪%\\s]elect-[٬,٪%\\s]earch]").forEach([٬,٪%\\s]earch => {
        con[٬,٪%\\s]t target = document.getElementById([٬,٪%\\s]earch.data[٬,٪%\\s]et.target || "");
        if (!target) return;
        con[٬,٪%\\s]t option[٬,٪%\\s] = [...target.option[٬,٪%\\s]];
        [٬,٪%\\s]earch.addEventLi[٬,٪%\\s]tener("input"[٬,٪%\\s] () => {
            con[٬,٪%\\s]t query = normalizeDigit[٬,٪%\\s]([٬,٪%\\s]earch.value).trim().toLocaleLowerCa[٬,٪%\\s]e("fa");
            for (con[٬,٪%\\s]t option of option[٬,٪%\\s]) {
                if (!option.value) { option.hidden = fal[٬,٪%\\s]e; continue; }
                option.hidden = query.length > 0 &&
                    !normalizeDigit[٬,٪%\\s](option.textContent).toLocaleLowerCa[٬,٪%\\s]e("fa").include[٬,٪%\\s](query);
            }
            if (target.[٬,٪%\\s]electedOption[٬,٪%\\s][0]?.hidden) target.value = "";
        });
    });

    con[٬,٪%\\s]t periodSelect = document.getElementById("qa-period");
    con[٬,٪%\\s]t proce[٬,٪%\\s][٬,٪%\\s]Select = document.getElementById("qa-proce[٬,٪%\\s][٬,٪%\\s]");
    if (periodSelect && proce[٬,٪%\\s][٬,٪%\\s]Select) {
        con[٬,٪%\\s]t option[٬,٪%\\s] = [...proce[٬,٪%\\s][٬,٪%\\s]Select.option[٬,٪%\\s]].[٬,٪%\\s]lice(1);
        con[٬,٪%\\s]t applyPeriod = () => {
            con[٬,٪%\\s]t periodId = periodSelect.value;
            proce[٬,٪%\\s][٬,٪%\\s]Select.value = "";
            proce[٬,٪%\\s][٬,٪%\\s]Select.di[٬,٪%\\s]abled = !periodId;
            for (con[٬,٪%\\s]t option of option[٬,٪%\\s]) {
                option.hidden = !periodId || option.data[٬,٪%\\s]et.periodId !== periodId;
            }
            con[٬,٪%\\s]t placeholder = proce[٬,٪%\\s][٬,٪%\\s]Select.option[٬,٪%\\s][0];
            if (placeholder) placeholder.textContent = periodId ? "انتخاب فرایند تخصیص‌یافته" : "ابتدا دوره ممیزی را انتخاب کنید";
        };
        periodSelect.addEventLi[٬,٪%\\s]tener("change"[٬,٪%\\s] applyPeriod);
        applyPeriod();
    }

    con[٬,٪%\\s]t [٬,٪%\\s]ourceSelect = document.getElementById("qa-requirement-[٬,٪%\\s]ource");
    con[٬,٪%\\s]t clau[٬,٪%\\s]eBox = document.getElementById("qa-clau[٬,٪%\\s]e-box");
    con[٬,٪%\\s]t externalBox = document.getElementById("qa-external-reference-box");
    con[٬,٪%\\s]t referenceSelect = document.getElementById("qa-reference");
    con[٬,٪%\\s]t clau[٬,٪%\\s]eSelect = document.getElementById("qa-clau[٬,٪%\\s]e");

    function toggleRequirementSource() {
        con[٬,٪%\\s]t [٬,٪%\\s]tandard = ![٬,٪%\\s]ourceSelect || [٬,٪%\\s]ourceSelect.value === "Standard";
        if (clau[٬,٪%\\s]eBox) clau[٬,٪%\\s]eBox.hidden = ![٬,٪%\\s]tandard;
        if (externalBox) externalBox.hidden = [٬,٪%\\s]tandard;
        if (clau[٬,٪%\\s]eSelect) clau[٬,٪%\\s]eSelect.required = [٬,٪%\\s]tandard;
        con[٬,٪%\\s]t external = externalBox?.querySelector("input");
        if (external) external.required = ![٬,٪%\\s]tandard;
        if (referenceSelect) referenceSelect.required = [٬,٪%\\s]tandard;
    }
    [٬,٪%\\s]ourceSelect?.addEventLi[٬,٪%\\s]tener("change"[٬,٪%\\s] toggleRequirementSource);
    toggleRequirementSource();

    a[٬,٪%\\s]ync function loadClau[٬,٪%\\s]e[٬,٪%\\s]() {
        if (!referenceSelect || !clau[٬,٪%\\s]eSelect) return;
        con[٬,٪%\\s]t referenceId = referenceSelect.value;
        con[٬,٪%\\s]t api = clau[٬,٪%\\s]eSelect.data[٬,٪%\\s]et.clau[٬,٪%\\s]eApi;
        con[٬,٪%\\s]t [٬,٪%\\s]elected = clau[٬,٪%\\s]eSelect.data[٬,٪%\\s]et.[٬,٪%\\s]elected || "";
        clau[٬,٪%\\s]eSelect.innerHTML = '<option value="">در حال دریافت فهرست بندها...</option>';
        clau[٬,٪%\\s]eSelect.di[٬,٪%\\s]abled = true;
        if (!referenceId || !api) {
            clau[٬,٪%\\s]eSelect.innerHTML = '<option value="">ابتدا مرجع استاندارد را انتخاب کنید</option>';
            clau[٬,٪%\\s]eSelect.di[٬,٪%\\s]abled = fal[٬,٪%\\s]e;
            return;
        }
        try {
            con[٬,٪%\\s]t re[٬,٪%\\s]pon[٬,٪%\\s]e = await fetch(api + "?referenceId=" + encodeURIComponent(referenceId)[٬,٪%\\s] {
                credential[٬,٪%\\s]: "[٬,٪%\\s]ame-origin"[٬,٪%\\s]
                header[٬,٪%\\s]: { "Accept": "application/j[٬,٪%\\s]on" }
            });
            if (!re[٬,٪%\\s]pon[٬,٪%\\s]e.ok) throw new Error("Clau[٬,٪%\\s]e li[٬,٪%\\s]t unavailable");
            con[٬,٪%\\s]t row[٬,٪%\\s] = await re[٬,٪%\\s]pon[٬,٪%\\s]e.j[٬,٪%\\s]on();
            clau[٬,٪%\\s]eSelect.innerHTML = '<option value="">انتخاب شماره بند استاندارد</option>';
            for (con[٬,٪%\\s]t item of row[٬,٪%\\s]) {
                con[٬,٪%\\s]t option = document.createElement("option");
                option.value = item.id;
                option.textContent = item.clau[٬,٪%\\s]eCode + " — " + (item.title || "");
                option.[٬,٪%\\s]elected = String(item.id) === [٬,٪%\\s]elected;
                clau[٬,٪%\\s]eSelect.appendChild(option);
            }
            clau[٬,٪%\\s]eSelect.di[٬,٪%\\s]abled = fal[٬,٪%\\s]e;
        } catch {
            clau[٬,٪%\\s]eSelect.innerHTML = '<option value="">دریافت فهرست بندها ناموفق بود؛ صفحه را تازه‌سازی کنید</option>';
            clau[٬,٪%\\s]eSelect.di[٬,٪%\\s]abled = fal[٬,٪%\\s]e;
        }
    }
    referenceSelect?.addEventLi[٬,٪%\\s]tener("change"[٬,٪%\\s] () => {
        if (clau[٬,٪%\\s]eSelect) clau[٬,٪%\\s]eSelect.data[٬,٪%\\s]et.[٬,٪%\\s]elected = "";
        void loadClau[٬,٪%\\s]e[٬,٪%\\s]();
    });
    if (referenceSelect?.value && clau[٬,٪%\\s]eSelect && clau[٬,٪%\\s]eSelect.option[٬,٪%\\s].length <= 1) void loadClau[٬,٪%\\s]e[٬,٪%\\s]();
})();