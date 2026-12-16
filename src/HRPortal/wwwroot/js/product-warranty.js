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

    const readerElement = document.querySelector("[data-pw-qr-reader]");
    const qrForm = document.querySelector("[data-pw-qr-form]");
    if (!qrForm) return;

    const hardwareInput = document.querySelector("[data-pw-qr-input]");
    const mode = qrForm.dataset.pwMode;
    const statusElement = document.getElementById(mode === "query" ? "pw-query-status" : "pw-scan-status");
    const startButton = document.getElementById("pw-start-camera");
    const stopButton = document.getElementById("pw-stop-camera");
    let scanner = null;
    let busy = false;
    let started = false;

    const setStatus = (message, isError = false) => {
        if (!statusElement) return;
        statusElement.textContent = message;
        statusElement.style.borderColor = isError ? "#dfc3c0" : "#dce5ed";
        statusElement.style.background = isError ? "#fbf3f2" : "#f7fafc";
        statusElement.style.color = isError ? "#954640" : "#45637d";
    };

    // QR payload layout: two-digit product code, one year digit,
    // one encoded month letter, and a two-digit encoded day.
    const hasWarrantyQrPrefix = value => /^\p{Nd}{3}\p{L}\p{Nd}{2}/u.test(value);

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

    const stopScanner = async () => {
        if (!scanner || !started) return;
        try { await scanner.stop(); } catch { }
        started = false;
    };

    const processQr = async (decodedText, source) => {
        const qr = String(decodedText || "").trim();
        if (busy) return;
        if (!hasWarrantyQrPrefix(qr)) {
            setStatus("کد خوانده‌شده ساختار QR گارانتی را ندارد؛ فقط QR محصول با قالب تعریف‌شده پذیرفته می‌شود.", true);
            if (source === "camera" && started) await stopScanner();
            if (hardwareInput) {
                hardwareInput.value = "";
                if (source === "hardware") hardwareInput.focus();
            }
            return;
        }

        busy = true;
        const restartCamera = started;
        if (restartCamera) await stopScanner();
        let shouldRestartCamera = restartCamera;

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
                if (data.count >= data.expected) {
                    setStatus("تعداد اعلامی محموله تکمیل شد؛ برای بازبینی به پیش‌نمایش بروید.");
                    shouldRestartCamera = false;
                }
            } else {
                showInquiryResult(data);
                setStatus(data.found
                    ? "نتیجه استعلام پیدا و ذخیره شد."
                    : "سابقه شروع گارانتی پیدا نشد؛ نتیجه استعلام برای پیگیری ذخیره شد.", !data.found);
            }
        } catch (error) {
            setStatus("ارتباط با سامانه یا ثبت نتیجه با خطا مواجه شد. دوباره تلاش کنید.", true);
        } finally {
            busy = false;
            if (hardwareInput) {
                hardwareInput.value = "";
                if (source === "hardware") hardwareInput.focus();
            }
            if (shouldRestartCamera) window.setTimeout(startScanner, 700);
        }
    };

    const startScanner = async () => {
        if (!readerElement) return;
        if (started) return;
        if (!window.Html5Qrcode || !window.Html5QrcodeSupportedFormats) {
            setStatus("کتابخانه اسکن QR بارگذاری نشد؛ از بارکدخوان دستی QR-only استفاده کنید.", true);
            return;
        }
        try {
            if (!scanner) {
                scanner = new Html5Qrcode(readerElement.id, {
                    verbose: false,
                    formatsToSupport: [Html5QrcodeSupportedFormats.QR_CODE]
                });
            }
            await scanner.start(
                { facingMode: "environment" },
                { fps: 10, qrbox: { width: 250, height: 250 }, aspectRatio: 1.0 },
                decodedText => { void processQr(decodedText, "camera"); },
                () => { }
            );
            started = true;
            setStatus("دوربین فعال است؛ فقط QR Code محصول را داخل کادر اسکن قرار دهید.");
        } catch (error) {
            setStatus("راه‌اندازی دوربین ممکن نشد. مجوز دوربین و استفاده از HTTPS را بررسی کنید؛ می‌توانید از بارکدخوان دستی استفاده کنید.", true);
        }
    };

    hardwareInput?.addEventListener("keydown", event => {
        if (event.key === "Enter") {
            event.preventDefault();
            const value = hardwareInput.value;
            void processQr(value, "hardware");
        }
    });
    startButton?.addEventListener("click", startScanner);
    stopButton?.addEventListener("click", async () => {
        await stopScanner();
        setStatus("دوربین متوقف شد؛ ورودی بارکدخوان دستی همچنان فعال است.");
        hardwareInput?.focus();
    });

    if (readerElement) {
        if (window.Html5Qrcode) void startScanner();
        else setStatus("در حال آماده‌سازی اسکنر QR...", false);
    } else {
        hardwareInput?.focus();
        setStatus("بارکدخوان دستی را متصل کنید و QR محصول را اسکن کنید.");
    }
})();
