(() => {
    const form = document.getElementById("oa-survey-form");
    if (!form) return;

    const steps = Array.from(form.querySelectorAll(".oa-wizard-step"));
    const groups = Array.from(form.querySelectorAll("[data-survey-group]"));
    const previous = document.getElementById("oa-prev");
    const next = document.getElementById("oa-next");
    const submit = document.getElementById("oa-submit");
    const progress = document.getElementById("oa-progress-bar");
    const progressLabel = document.getElementById("oa-step-label");
    const progressPercent = document.getElementById("oa-progress-percent");
    const preview = document.getElementById("oa-preview");
    const grandTotal = document.getElementById("oa-grand-total");
    const finalIndex = steps.length - 1;
    let current = 0;

    const digits = value => String(value).replace(/\d/g, d => "۰۱۲۳۴۵۶۷۸۹"[Number(d)]);
    const scoreOf = select => Number.parseInt(select.value, 10) || 0;

    function updateTotals() {
        groups.forEach(group => {
            const selects = Array.from(group.querySelectorAll(".oa-score-select"));
            const total = selects.reduce((sum, item) => sum + scoreOf(item), 0);
            const target = group.querySelector("[data-section-total]");
            if (target) target.textContent = digits(total);
        });
    }

    function buildPreview() {
        preview.replaceChildren();
        let allTotal = 0;
        groups.forEach(group => {
            const selects = Array.from(group.querySelectorAll(".oa-score-select"));
            const total = selects.reduce((sum, item) => sum + scoreOf(item), 0);
            allTotal += total;

            const card = document.createElement("section");
            card.className = "oa-preview-section";
            const heading = document.createElement("h4");
            heading.textContent = group.dataset.type || "";
            const table = document.createElement("table");
            table.className = "oa-preview-table";
            const body = document.createElement("tbody");

            selects.forEach(select => {
                const row = document.createElement("tr");
                const questionCell = document.createElement("td");
                const questionRow = select.closest("tr");
                questionCell.textContent = questionRow?.querySelector("td:nth-child(2) strong")?.textContent || "";
                const choiceCell = document.createElement("td");
                choiceCell.textContent = select.options[select.selectedIndex]?.textContent || "بدون پاسخ";
                const scoreCell = document.createElement("td");
                scoreCell.textContent = select.value ? digits(select.value) : "—";
                row.append(questionCell, choiceCell, scoreCell);
                body.appendChild(row);
            });

            table.appendChild(body);
            const totalLine = document.createElement("div");
            totalLine.className = "oa-preview-total";
            totalLine.textContent = "مجموع امتیاز بخش: " + digits(total) + " از " + digits(selects.length * 5);
            card.append(heading, table, totalLine);
            preview.appendChild(card);
        });
        grandTotal.textContent = digits(allTotal);
    }

    function render() {
        steps.forEach((step, index) => {
            step.hidden = index !== current;
        });
        previous.disabled = current === 0;
        next.hidden = current === finalIndex;
        submit.hidden = current !== finalIndex;
        const percent = Math.round(((current + 1) / steps.length) * 100);
        progress.style.width = percent + "%";
        progressLabel.textContent = "مرحله " + digits(current + 1) + " از " + digits(steps.length);
        progressPercent.textContent = digits(percent) + "٪";
        if (current === finalIndex) buildPreview();
        window.scrollTo({ top: form.getBoundingClientRect().top + window.scrollY - 24, behavior: "smooth" });
    }

    function validateCurrent() {
        if (current === 0) {
            const period = document.getElementById("oa-period");
            if (!period.value) {
                period.focus();
                period.setCustomValidity("لطفاً یک دوره نگرش‌سنجی انتخاب کنید.");
                period.reportValidity();
                period.setCustomValidity("");
                return false;
            }
            return true;
        }

        const group = groups[current - 1];
        if (!group) return true;
        const missing = Array.from(group.querySelectorAll(".oa-score-select")).find(select => !select.value);
        if (missing) {
            missing.focus();
            missing.setCustomValidity("برای ادامه، گزینه ارزشیابی همه پرسش‌های این بخش را انتخاب کنید.");
            missing.reportValidity();
            missing.setCustomValidity("");
            return false;
        }
        return true;
    }

    groups.forEach(group => {
        group.addEventListener("change", updateTotals);
    });
    next.addEventListener("click", () => {
        if (!validateCurrent()) return;
        current = Math.min(finalIndex, current + 1);
        updateTotals();
        render();
    });
    previous.addEventListener("click", () => {
        current = Math.max(0, current - 1);
        render();
    });
    form.addEventListener("submit", event => {
        if (current !== finalIndex) {
            event.preventDefault();
            return;
        }
        const incomplete = groups.flatMap(group => Array.from(group.querySelectorAll(".oa-score-select")))
            .find(select => !select.value);
        if (incomplete) {
            event.preventDefault();
            alert("همه پرسش‌ها باید ارزشیابی شوند.");
            const groupIndex = groups.indexOf(incomplete.closest("[data-survey-group]"));
            current = groupIndex + 1;
            render();
            incomplete.focus();
            return;
        }
        if (!window.confirm("آیا از ثبت نهایی پاسخ‌های نگرش‌سنجی اطمینان دارید؟ پس از ثبت، امکان ویرایش وجود ندارد.")) {
            event.preventDefault();
        }
    });

    updateTotals();
    render();
})();