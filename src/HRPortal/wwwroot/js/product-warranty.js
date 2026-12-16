(() => {
    const normalizeDigits = value => String(value)
        .replace(/[۰-۹]/g, d => String("۰۱۲۳۴۵۶۷۸۹".indexOf(d)))
        .replace(/[٠-٩]/g, d => String("٠١٢٣٤٥٦٧٨٩".indexOf(d)));

    document.querySelectorAll(".pw-filter-table").forEach(table => {
        const container = table.closest(".pw-card") || table.parentElement;
        const search = container?.querySelector(".pw-search");
        let rows = [...table.querySelectorAll("tbody tr")];
        let query = "";
        let page = 0;
        const paginate = table.dataset.pwPaginate === "true";
        let pageSize = Math.max(1, Number.parseInt(table.dataset.pwPageSize || "10", 10) || 10);
        let pager;

        if (paginate) {
            pager = document.createElement("div");
            pager.className = "pw-pagination";
            pager.innerHTML = '<span class="pw-page-info" aria-live="polite"></span><div class="pw-page-actions"><label>تعداد در صفحه<select class="pw-page-size"><option value="10">۱۰</option><option value="25">۲۵</option><option value="50">۵۰</option><option value="100">۱۰۰</option></select></label><button type="button" class="pw-btn pw-btn-small pw-btn-outline pw-prev">قبلی</button><span class="pw-page-number"></span><button type="button" class="pw-btn pw-btn-small pw-btn-outline pw-next">بعدی</button></div>';
            table.parentElement.insertAdjacentElement("afterend", pager);
            const size = pager.querySelector(".pw-page-size");
            const prev = pager.querySelector(".pw-prev");
            const next = pager.querySelector(".pw-next");
            size.value = String(pageSize);
            size.addEventListener("change", () => { pageSize = Number.parseInt(size.value, 10); page = 0; render(); });
            prev.addEventListener("click", () => { page = Math.max(0, page - 1); render(); });
            next.addEventListener("click", () => { page += 1; render(); });
        }

        function render() {
            rows = [...table.querySelectorAll("tbody tr")];
            const filtered = rows.filter(row => row.textContent.toLocaleLowerCase("fa").includes(query));
            const totalPages = paginate ? Math.max(1, Math.ceil(filtered.length / pageSize)) : 1;
            page = Math.min(page, totalPages - 1);
            const start = paginate ? page * pageSize : 0;
            const visible = new Set(filtered.slice(start, paginate ? start + pageSize : filtered.length));
            rows.forEach(row => { row.hidden = !visible.has(row); });
            if (pager) {
                pager.querySelector(".pw-page-info").textContent = "نمایش " + (filtered.length ? start + 1 : 0) + " تا " + Math.min(start + pageSize, filtered.length) + " از " + filtered.length + " ردیف";
                pager.querySelector(".pw-page-number").textContent = "صفحه " + (page + 1) + " از " + totalPages;
                pager.querySelector(".pw-prev").disabled = page === 0;
                pager.querySelector(".pw-next").disabled = page >= totalPages - 1;
            }
        }

        search?.addEventListener("input", () => { query = search.value.trim().toLocaleLowerCase("fa"); page = 0; render(); });

        table.querySelectorAll("thead th").forEach((th, column) => {
            th.tabIndex = 0;
            th.title = "برای مرتب‌سازی کلیک کنید";
            let ascending = true;
            const sort = () => {
                rows.sort((a, b) => {
                    const left = normalizeDigits(a.cells[column]?.textContent.trim() || "");
                    const right = normalizeDigits(b.cells[column]?.textContent.trim() || "");
                    const clean = v => v.replace(/[٬,٪%\s]/g, "");
                    const aNum = Number(clean(left));
                    const bNum = Number(clean(right));
                    const numeric = left !== "" && right !== "" && Number.isFinite(aNum) && Number.isFinite(bNum);
                    const result = numeric ? aNum - bNum : left.localeCompare(right, "fa", { numeric: true, sensitivity: "base" });
                    return ascending ? result : -result;
                });
                rows.forEach(row => table.tBodies[0].appendChild(row));
                ascending = !ascending;
                page = 0;
                render();
            };
            th.addEventListener("click", sort);
            th.addEventListener("keydown", event => {
                if (event.key === "Enter" || event.key === " ") { event.preventDefault(); sort(); }
            });
        });
        table.addEventListener("pw:rowschanged", () => { page = 0; render(); });
        if (paginate) render();
    });

    const qrForm = document.querySelector("[data-pw-qr-form]");
    if (!qrForm) return;

    const hardwareInput = document.querySelector("[data-pw-qr-input]");
    const mode = qrForm.dataset.pwMode;
    const statusElement = document.getElementById(mode === "query" ? "pw-query-status" : "pw-scan-status");
    const focusButton = document.getElementById("pw-focus-scanner");
    let busy = false;
    const pendingQrs = [];
    let fallbackBuffer = "";
    let fallbackLastKeyAt = 0;

    const setStatus = (message, isError = false) => {
        if (!statusElement) return;
        statusElement.textContent = message;
        statusElement.style.borderColor = isError ? "#dfc3c0" : "#dce5ed";
        statusElement.style.background = isError ? "#fbf3f2" : "#f7fafc";
        statusElement.style.color = isError ? "#954640" : "#45637d";
    };

    // The handheld reader must be configured as USB HID / keyboard wedge.
    // Its rapid key stream is entered here and submitted by an Enter suffix.
    const hasWarrantyQrPrefix = value => /^\p{Nd}{3}\p{L}\p{Nd}{2}/u.test(String(value || "").trim());
    const focusHardwareInput = () => {
        if (!hardwareInput || busy) return;
        try { hardwareInput.focus({ preventScroll: true }); } catch { hardwareInput.focus(); }
    };
    const clearHardwareInput = () => {
        if (hardwareInput) hardwareInput.value = "";
    };

    const addRegistrationRow = item => {
        const tbody = document.getElementById("pw-registration-rows");
        if (!tbody) return;
        document.getElementById("pw-no-rows")?.remove();
        const row = document.createElement("tr");
        const values = [tbody.rows.length + 1, item.productCode, item.productTitle, item.packageDate, item.warrantyStartDate, item.scannedAt || "—"];
        values.forEach((value, index) => {
            const cell = document.createElement("td");
            cell.textContent = String(value ?? "");
            if (index === 1) cell.className = "pw-code";
            row.appendChild(cell);
        });
        tbody.appendChild(row);
        tbody.closest("table")?.dispatchEvent(new Event("pw:rowschanged"));
        const count = document.getElementById("pw-table-count");
        if (count) count.textContent = String(tbody.rows.length);
    };

    const showInquiryResult = data => {
        const panel = document.getElementById("pw-query-result");
        if (!panel) return;
        panel.hidden = false;
        document.getElementById("pw-result-query-date").textContent = data.queryDate || "";
        document.getElementById("pw-result-title").textContent = data.found ? "نتیجه استعلام گارانتی" : "سابقه‌ای برای این QR پیدا نشد";
        document.getElementById("pw-result-message").textContent = data.message || "";
        const set = (id, value) => {
            const element = document.getElementById(id);
            if (element) element.textContent = value == null || value === "" ? "—" : String(value);
        };
        if (!data.found) {
            ["pw-result-product","pw-result-code","pw-result-start","pw-result-elapsed","pw-result-remaining","pw-result-customer","pw-result-shipment","pw-result-package","pw-result-duration"].forEach(id => set(id, "—"));
            set("pw-result-validity", "هیچ ثبت قطعی برای این QR وجود ندارد.");
            return;
        }
        set("pw-result-product", data.productTitle);
        set("pw-result-code", "کد محصول: " + data.productCode);
        set("pw-result-start", data.warrantyStartDate);
        set("pw-result-elapsed", Number(data.elapsedDays).toLocaleString("fa-IR") + " روز");
        set("pw-result-remaining", data.daysRemaining == null ? "تعریف نشده" : Number(data.daysRemaining).toLocaleString("fa-IR") + " روز");
        set("pw-result-validity", data.isWithinWarranty == null ? "مدت گارانتی برای این محصول تعریف نشده است." : (data.isWithinWarranty ? "در بازه گارانتی" : "مدت گارانتی سپری شده است."));
        set("pw-result-customer", data.customerName);
        set("pw-result-shipment", data.shipmentNumber);
        set("pw-result-package", data.packageDate);
        set("pw-result-duration", data.warrantyDurationDays == null ? "تعریف نشده" : Number(data.warrantyDurationDays).toLocaleString("fa-IR") + " روز");
    };

    const processQr = async (decodedText, source = "hardware") => {
        const qr = String(decodedText || "").trim();
        if (!qr) return;
        if (busy) {
            if (source !== "fallback") pendingQrs.push({ qr, source });
            clearHardwareInput();
            return;
        }
        if (!hasWarrantyQrPrefix(qr)) {
            setStatus("کد خوانده‌شده قالب QR گارانتی را ندارد؛ بارکدهای میله‌ای یا کدهای نامرتبط پذیرفته نمی‌شوند.", true);
            clearHardwareInput();
            if (source !== "fallback") focusHardwareInput();
            return;
        }

        busy = true;
        clearHardwareInput();
        try {
            const payload = new FormData(qrForm);
            payload.set("qrCode", qr);
            const response = await fetch(qrForm.action, {
                method: "POST",
                body: payload,
                credentials: "same-origin",
                headers: { "Accept": "application/json" }
            });
            const data = await response.json();

            if (!response.ok || data.ok === false) {
                setStatus(data.message || "ثبت یا استعلام QR انجام نشد.", true);
            } else if (mode === "scan") {
                addRegistrationRow(data.item);
                const count = document.getElementById("pw-registered-count");
                if (count) count.textContent = String(data.count);
                const progress = document.getElementById("pw-scan-progress");
                if (progress) progress.style.width = Math.min(100, data.count * 100 / Math.max(1, data.expected)) + "%";
                setStatus(data.message + " (" + data.count + " از " + data.expected + ")");
                if (data.count >= data.expected)
                    setStatus("تعداد اعلامی محموله تکمیل شد؛ برای بازبینی به پیش‌نمایش بروید.");
            } else {
                showInquiryResult(data);
                setStatus(data.found
                    ? "نتیجه استعلام پیدا و ذخیره شد."
                    : "سابقه شروع گارانتی پیدا نشد؛ نتیجه استعلام برای پیگیری ذخیره شد.", !data.found);
            }
        } catch {
            setStatus("ارتباط با سامانه یا ثبت نتیجه با خطا مواجه شد. ورودی بارکدخوان را بررسی و دوباره اسکن کنید.", true);
        } finally {
            busy = false;
            clearHardwareInput();
            if (source !== "fallback") focusHardwareInput();
            const next = pendingQrs.shift();
            if (next) void processQr(next.qr, next.source);
        }
    };

    const submitInputValue = () => {
        const value = hardwareInput?.value || "";
        if (!value.trim()) return;
        void processQr(value, "hardware");
    };

    hardwareInput?.addEventListener("keydown", event => {
        if (event.key === "Enter" || event.key === "Tab") {
            if (!hardwareInput.value.trim()) return;
            event.preventDefault();
            submitInputValue();
        }
    });

    // Fallback for scanners that send their keyboard stream while the page body
    // or a non-editable control has focus. Human typing into form fields is left alone.
    const isEditableTarget = target => !!target?.closest?.(
        'input, textarea, select, [contenteditable="true"], [role="textbox"]'
    );
    document.addEventListener("keydown", event => {
        if (!hardwareInput || event.target === hardwareInput || isEditableTarget(event.target)) {
            fallbackBuffer = "";
            fallbackLastKeyAt = 0;
            return;
        }
        if (event.ctrlKey || event.altKey || event.metaKey) {
            fallbackBuffer = "";
            fallbackLastKeyAt = 0;
            return;
        }

        const now = event.timeStamp || Date.now();
        if (event.key === "Enter" || event.key === "Tab") {
            if (fallbackBuffer.length >= 6 && now - fallbackLastKeyAt <= 250) {
                event.preventDefault();
                const scanned = fallbackBuffer;
                fallbackBuffer = "";
                fallbackLastKeyAt = 0;
                void processQr(scanned, "fallback");
            } else {
                fallbackBuffer = "";
                fallbackLastKeyAt = 0;
            }
            return;
        }

        if (/^[A-Za-z0-9۰-۹٠-٩]$/.test(event.key)) {
            if (fallbackLastKeyAt && now - fallbackLastKeyAt > 120)
                fallbackBuffer = "";
            fallbackBuffer += event.key;
            fallbackLastKeyAt = now;
            if (fallbackBuffer.length > 2800)
                fallbackBuffer = fallbackBuffer.slice(-2800);
            event.preventDefault();
            event.stopPropagation();
        } else if (event.key !== "Shift" && event.key !== "CapsLock") {
            fallbackBuffer = "";
            fallbackLastKeyAt = 0;
        }
    }, true);

    focusButton?.addEventListener("click", focusHardwareInput);
    window.addEventListener("focus", () => window.setTimeout(focusHardwareInput, 100));
    document.addEventListener("visibilitychange", () => {
        if (!document.hidden) window.setTimeout(focusHardwareInput, 100);
    });
    window.requestAnimationFrame(() => window.setTimeout(focusHardwareInput, 100));

    setStatus("بارکدخوان USB آماده است؛ ورودی را فعال نگه دارید و هر QR را اسکن کنید.");

})();
