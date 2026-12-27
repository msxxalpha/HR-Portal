(() => {
    const form = document.getElementById("oa-period-wizard-form");
    if (!form) return;

    const steps = Array.from(form.querySelectorAll("[data-period-step]"));
    const pills = Array.from(form.querySelectorAll("[data-step-pill]"));
    const rows = Array.from(form.querySelectorAll("[data-sample-row]"));
    const previous = document.getElementById("oa-period-prev");
    const next = document.getElementById("oa-period-next");
    const submit = document.getElementById("oa-period-submit");
    const progress = document.getElementById("oa-period-progress-bar");
    const label = document.getElementById("oa-period-step-label");
    const percentLabel = document.getElementById("oa-period-progress-percent");
    const confirmInput = document.getElementById("oa-confirm-final");
    let current = 0;

    const digits = value => String(value).replace(/\d/g, d => "۰۱۲۳۴۵۶۷۸۹"[Number(d)]);
    const number = input => Number.parseFloat(String(input?.value ?? "").replaceAll(",", "")) || 0;
    const formatted = value => Number(value || 0).toLocaleString("fa-IR", { maximumFractionDigits: 4 });
    const output = (row, selector, value) => {
        const element = row.querySelector(selector);
        if (element) element.textContent = formatted(value);
    };

    function recalculateRow(row) {
        const pInput = row.querySelector("[data-p]");
        const qInput = row.querySelector("[data-q]");
        const nInput = row.querySelector("[data-n]");
        const dInput = row.querySelector("[data-d]");
        const zInput = row.querySelector("[data-z]");
        const numeratorInput = row.querySelector("[data-numerator]");
        const qOverride = row.querySelector("[data-q-override]");
        const numeratorOverride = row.querySelector("[data-numerator-override]");

        const p = number(pInput);
        if (qOverride?.value !== "true") qInput.value = String(Math.max(0, 1 - p));
        const q = number(qInput);
        const population = Math.max(0, Math.trunc(number(nInput)));
        const d = number(dInput);
        const z = number(zInput);
        if (numeratorOverride?.value !== "true") {
            const numerator = d > 0 ? (z * z * p * q) / (d * d) : 0;
            numeratorInput.value = Number.isFinite(numerator) ? String(numerator) : "";
        }

        const numerator = number(numeratorInput);
        const denominator = population > 0 ? 1 + (1 / population) * (numerator - 1) : 0;
        const sample = population > 0 && denominator > 0 ? numerator / denominator : 0;
        const required = Math.ceil(Math.max(0, sample) - 1e-10);
        row.dataset.calculated = String(Number.isFinite(sample) ? sample : 0);
        row.dataset.required = String(required);
        output(row, "[data-denominator]", denominator);
        output(row, "[data-sample]", sample);
        output(row, "[data-required]", required);
    }

    function totals() {
        let exact = 0;
        let required = 0;
        rows.forEach(row => {
            exact += Number.parseFloat(row.dataset.calculated || "0") || 0;
            required += Number.parseInt(row.dataset.required || "0", 10) || 0;
        });
        document.getElementById("oa-sample-total-exact")?.replaceChildren(document.createTextNode(formatted(exact)));
        document.getElementById("oa-sample-total-required")?.replaceChildren(document.createTextNode(formatted(required)));
        document.getElementById("oa-preview-total-exact")?.replaceChildren(document.createTextNode(formatted(exact)));
        document.getElementById("oa-preview-total-required")?.replaceChildren(document.createTextNode(formatted(required)));
        return { exact, required };
    }

    function buildPreview() {
        const title = form.querySelector('[name="Title"]').value.trim();
        const code = form.querySelector('[name="Code"]').value.trim() || "تولید خودکار";
        const dates = [
            ["شروع دوره", form.querySelector('[name="PeriodStartJalali"]').value],
            ["پایان دوره", form.querySelector('[name="PeriodEndJalali"]').value],
            ["شروع پاسخ‌گویی", form.querySelector('[name="ResponseStartJalali"]').value],
            ["پایان پاسخ‌گویی", form.querySelector('[name="ResponseEndJalali"]').value],
            ["وضعیت", form.querySelector('[name="IsEnabled"]')?.checked ? "فعال" : "غیرفعال"],
            ["کد دوره", code],
            ["عنوان دوره", title]
        ];
        const info = document.getElementById("oa-period-preview-info");
        info.replaceChildren();
        dates.forEach(([caption, value]) => {
            const cell = document.createElement("div");
            const small = document.createElement("small");
            const strong = document.createElement("strong");
            small.textContent = caption;
            strong.textContent = value || "—";
            cell.append(small, strong);
            info.appendChild(cell);
        });

        const wrapper = document.getElementById("oa-period-preview-table");
        wrapper.replaceChildren();
        const table = document.createElement("table");
        const thead = document.createElement("thead");
        const head = document.createElement("tr");
        ["عنوان واحد", "p", "q", "N", "d", "z", "صورت کسر", "مخرج کسر", "تعداد نمونه", "حد مشارکت"].forEach(value => {
            const th = document.createElement("th");
            th.textContent = value;
            head.appendChild(th);
        });
        thead.appendChild(head);
        const body = document.createElement("tbody");

        rows.forEach(row => {
            const cells = [
                row.querySelector("td:first-child strong")?.textContent || "",
                row.querySelector("[data-p]")?.value || "",
                row.querySelector("[data-q]")?.value || "",
                row.querySelector("[data-n]")?.value || "",
                row.querySelector("[data-d]")?.value || "",
                row.querySelector("[data-z]")?.value || "",
                row.querySelector("[data-numerator]")?.value || "",
                row.querySelector("[data-denominator]")?.textContent || "",
                row.querySelector("[data-sample]")?.textContent || "",
                row.querySelector("[data-required]")?.textContent || ""
            ];
            const tr = document.createElement("tr");
            cells.forEach(value => {
                const td = document.createElement("td");
                td.textContent = value;
                tr.appendChild(td);
            });
            body.appendChild(tr);
        });
        table.append(thead, body);
        wrapper.appendChild(table);
    }

    function validateCurrent() {
        if (current === 0) {
            const required = Array.from(steps[0].querySelectorAll("[required]"));
            const invalid = required.find(input => !input.checkValidity());
            if (invalid) {
                invalid.reportValidity();
                invalid.focus();
                return false;
            }
        }
        if (current === 1) {
            if (rows.length === 0) {
                alert("برای تعریف دوره حداقل یک واحد سازمانی واجد شرایط لازم است.");
                return false;
            }
            for (const row of rows) {
                const inputs = Array.from(row.querySelectorAll("input[type=number][required]"));
                const invalid = inputs.find(input => !input.checkValidity());
                if (invalid) {
                    invalid.reportValidity();
                    invalid.focus();
                    return false;
                }
            }
            const result = totals();
            if (result.required < 1) {
                alert("حجم نمونه کل صفر است. مقادیر N و پارامترهای محاسبه را بررسی کنید.");
                return false;
            }
        }
        return true;
    }

    function render() {
        steps.forEach((step, index) => step.hidden = index !== current);
        pills.forEach((pill, index) => pill.classList.toggle("active", index === current));
        previous.disabled = current === 0;
        next.hidden = current === steps.length - 1;
        submit.hidden = current !== steps.length - 1;
        const percent = Math.round(((current + 1) / steps.length) * 100);
        progress.style.width = percent + "%";
        label.textContent = "مرحله " + digits(current + 1) + " از " + digits(steps.length);
        percentLabel.textContent = digits(percent) + "٪";
        if (current === 2) buildPreview();
    }

    rows.forEach(row => {
        row.querySelector("[data-p]")?.addEventListener("input", () => {
            recalculateRow(row);
            totals();
        });
        row.querySelector("[data-q]")?.addEventListener("input", () => {
            row.querySelector("[data-q-override]").value = "true";
            recalculateRow(row);
            totals();
        });
        row.querySelector("[data-n]")?.addEventListener("input", () => {
            recalculateRow(row);
            totals();
        });
        row.querySelector("[data-d]")?.addEventListener("input", () => {
            recalculateRow(row);
            totals();
        });
        row.querySelector("[data-z]")?.addEventListener("input", () => {
            recalculateRow(row);
            totals();
        });
        row.querySelector("[data-numerator]")?.addEventListener("input", () => {
            row.querySelector("[data-numerator-override]").value = "true";
            recalculateRow(row);
            totals();
        });
        recalculateRow(row);
    });
    totals();

    next.addEventListener("click", () => {
        if (!validateCurrent()) return;
        current = Math.min(steps.length - 1, current + 1);
        render();
        window.scrollTo({ top: form.getBoundingClientRect().top + window.scrollY - 24, behavior: "smooth" });
    });
    previous.addEventListener("click", () => {
        current = Math.max(0, current - 1);
        render();
        window.scrollTo({ top: form.getBoundingClientRect().top + window.scrollY - 24, behavior: "smooth" });
    });
    form.addEventListener("submit", event => {
        if (current !== steps.length - 1) {
            event.preventDefault();
            return;
        }
        const result = totals();
        if (result.required < 1) {
            event.preventDefault();
            alert("حجم نمونه عملیاتی باید حداقل یک نفر باشد.");
            current = 1;
            render();
            return;
        }
        if (!window.confirm("آیا پیش‌نمایش دوره و جدول حجم نمونه را تأیید و ذخیره می‌کنید؟")) {
            event.preventDefault();
            return;
        }
        confirmInput.value = "true";
    });

    render();
})();
