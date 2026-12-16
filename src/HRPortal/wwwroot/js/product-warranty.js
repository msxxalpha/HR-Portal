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
    if (!hardwareInput) return;

    const mode = qrForm.dataset.pwMode;
    const statusElement = document.getElementById(mode === "query" ? "pw-query-status" : "pw-scan-status");
    const queue = [];
    let busy = false;
    let burstCharCount = 0;
    let lastKeyAt = 0;
    let scanIdleTimer = null;

    const setStatus = (message, isError = false) => {
        if (!statusElement) return;
        statusElement.textContent = message;
        statusElement.style.borderColor = isError ? "#dfc3c0" : "#dce5ed";
        statusElement.style.background = isError ? "#fbf3f2" : "#f7fafc";
        statusElement.style.color = isError ? "#954640" : "#45637d";
    };

    // QR payload layout: two-digit product code, one year digit,
    // one encoded month letter, and a two-digit day.
    const hasWarrantyQrPrefix = value => /^\p{Nd}{3}\p{L}\p{Nd}{2}/u.test(value);

    const resetBurst = () => {
        if (scanIdleTimer) window.clearTimeout(scanIdleTimer);
        scanIdleTimer = null;
        burstCharCount = 0;
        lastKeyAt = 0;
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
        const liveTable = tbody.closest("table");
        liveTable?.dispatchEvent(new Event("pw:rowschanged"));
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

    const processQueue = async () => {
        if (busy || queue.length === 0) return;

        busy = true;
        const qr = queue.shift();

        try {
            const payload = new FormData(qrForm);
            payload.set("qrCode", qr);
            const response = await fetch(qrForm.action, {
                method: "POST",
                body: payload,
                credentials: "same-origin",
                headers: { "Accept": "application/json" }
            });
            const data = await response.json().catch(() => ({ ok: false, message: "پاسخ معتبری از سامانه دریافت نشد." }));

            if (!response.ok || data.ok === false) {
                setStatus(data.message || "ثبت یا استعلام QR انجام نشد.", true);
            } else if (mode === "scan") {
                addRegistrationRow(data.item);
                const count = document.getElementById("pw-registered-count");
                if (count) count.textContent = String(data.count);
                const progress = document.getElementById("pw-scan-progress");
                if (progress) progress.style.width = Math.min(100, data.count * 100 / Math.max(1, data.expected)) + "%";
                setStatus(data.message + " (" + data.count + " از " + data.expected + ")");
                if (data.count >= data.expected) {
                    setStatus("تعداد اعلامی محموله تکمیل شد؛ برای بازبینی به پیش‌نمایش بروید.");
                }
            } else {
                showInquiryResult(data);
                setStatus(data.found
                    ? "نتیجه استعلام پیدا و ذخیره شد؛ آماده اسکن QR بعدی هستید."
                    : "سابقه شروع گارانتی پیدا نشد؛ نتیجه استعلام ذخیره شد. آماده اسکن بعدی هستید.", !data.found);
            }
        } catch (error) {
            setStatus("ارتباط با سامانه یا ثبت نتیجه با خطا مواجه شد. دوباره اسکن کنید.", true);
        } finally {
            busy = false;
            if (queue.length > 0) void processQueue();
        }
    };

    const enqueueQr = decodedText => {
        const qr = String(decodedText || "").replace(/[\r\n\t]/g, "").trim();
        if (!qr) return;

        if (!hasWarrantyQrPrefix(qr)) {
            setStatus("کد دریافتی با ساختار QR گارانتی مطابقت ندارد؛ فقط QR محصولات این سامانه پذیرفته می‌شود.", true);
            return;
        }

        queue.push(qr);
        if (busy || queue.length > 1) {
            setStatus("QR دریافت شد و در صف ثبت قرار گرفت؛ اسکن بعدی را ادامه دهید.");
        } else {
            setStatus("QR دریافت شد؛ در حال ثبت یا استعلام...");
        }
        void processQueue();
    };

    const consumeHardwareInput = () => {
        const value = hardwareInput.value;
        const isScannerBurst = burstCharCount >= 3;
        resetBurst();
        hardwareInput.value = "";

        if (!value.trim()) return;
        if (!isScannerBurst) {
            setStatus("برای دریافت کد، QR را با بارکدخوان دستی USB اسکن کنید؛ ورود با تایپ دستی فعال نیست.", true);
            return;
        }

        enqueueQr(value);
    };

    hardwareInput.addEventListener("keydown", event => {
        if (event.key === "Enter" || event.key === "Tab") {
            if (event.key === "Enter" || burstCharCount >= 3) {
                event.preventDefault();
                if (event.key === "Enter") consumeHardwareInput();
                else consumeHardwareInput();
            }
            return;
        }

        if (event.key.length === 1 && !event.ctrlKey && !event.altKey && !event.metaKey) {
            const now = performance.now();
            burstCharCount = lastKeyAt > 0 && now - lastKeyAt <= 220 ? burstCharCount + 1 : 1;
            lastKeyAt = now;
        }
    });

    hardwareInput.addEventListener("input", () => {
        if (burstCharCount < 3) return;
        if (scanIdleTimer) window.clearTimeout(scanIdleTimer);
        scanIdleTimer = window.setTimeout(consumeHardwareInput, 280);
    });

    hardwareInput.addEventListener("blur", () => {
        resetBurst();
        if (hardwareInput.value && document.activeElement !== hardwareInput) {
            hardwareInput.value = "";
        }
    });

    document.addEventListener("click", event => {
        const target = event.target instanceof Element ? event.target : null;
        if (target?.closest("[data-pw-hid-panel]")) {
            hardwareInput.focus({ preventScroll: true });
            return;
        }
        if (target && !target.closest("input, select, textarea, button, a, [contenteditable='true']")) {
            hardwareInput.focus({ preventScroll: true });
        }
    });

    window.addEventListener("focus", () => {
        if (document.activeElement === document.body) hardwareInput.focus({ preventScroll: true });
    });

    hardwareInput.focus({ preventScroll: true });
    setStatus("بارکدخوان USB HID آماده است؛ QR محصول را اسکن کنید. نیازی به تایپ یا فشردن کلید توسط کاربر نیست.");
})();