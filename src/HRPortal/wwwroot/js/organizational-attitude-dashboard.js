(() => {
    const dataElement = document.getElementById("oa-dashboard-chart-data");
    if (!dataElement) return;

    let data;
    try {
        data = JSON.parse(dataElement.textContent || "{}");
    } catch {
        return;
    }

    const ns = "http://www.w3.org/2000/svg";
    const fa = value => new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 2 }).format(value);
    const configs = [
        { key: "age", kind: "line", coded: true },
        { key: "gender", kind: "bar", coded: true },
        { key: "education", kind: "bar", coded: true },
        { key: "seniority", kind: "line", coded: true },
        { key: "position", kind: "bar", coded: true },
        { key: "questionTypes", kind: "bar", coded: false }
    ];

    function element(name, attributes = {}, textContent = null) {
        const node = document.createElementNS(ns, name);
        Object.entries(attributes).forEach(([key, value]) => node.setAttribute(key, String(value)));
        if (textContent !== null) node.textContent = textContent;
        return node;
    }

    function wrapLabel(value, maxLength = 16) {
        const words = String(value || "").replace(/\//g, " / ").split(/\s+/).filter(Boolean);
        const lines = [];
        let line = "";
        for (const word of words) {
            const candidate = line ? line + " " + word : word;
            if (line && candidate.length > maxLength && lines.length < 2) {
                lines.push(line);
                line = word;
            } else {
                line = candidate;
            }
        }
        if (line) lines.push(line);
        return lines.slice(0, 3);
    }

    function renderChart(container, rows, kind, coded) {
        const values = (Array.isArray(rows) ? rows : [])
            .filter(x => Number.isFinite(Number(x.averageScore)))
            .sort((a, b) => coded ? Number(a.code) - Number(b.code) : Number(a.code) - Number(b.code));

        if (!values.length) {
            const empty = document.createElement("div");
            empty.className = "oa-chart-empty";
            empty.textContent = "برای این گروه هنوز پاسخ قابل تحلیل ثبت نشده است.";
            container.replaceChildren(empty);
            return;
        }

        const width = 840;
        const height = 330;
        const margin = { top: 26, right: 24, bottom: 86, left: 58 };
        const plotWidth = width - margin.left - margin.right;
        const plotHeight = height - margin.top - margin.bottom;
        const maxValue = Math.max(1, ...values.map(x => Number(x.averageScore)));
        const yMax = Math.max(5, Math.ceil(maxValue * 1.12 / 5) * 5);
        const x = index => values.length === 1
            ? margin.left + plotWidth / 2
            : margin.left + index * plotWidth / (values.length - 1);
        const y = value => margin.top + plotHeight - (Number(value) / yMax) * plotHeight;
        const svg = element("svg", {
            viewBox: `0 0 ${width} ${height}`,
            role: "img",
            "aria-label": "نمودار میانگین امتیاز کل گروه‌ها"
        });

        for (let tick = 0; tick <= 4; tick++) {
            const value = yMax * tick / 4;
            const yPos = y(value);
            svg.appendChild(element("line", {
                x1: margin.left, y1: yPos, x2: width - margin.right, y2: yPos,
                class: "oa-chart-gridline"
            }));
            svg.appendChild(element("text", {
                x: margin.left - 10, y: yPos + 4, "text-anchor": "end",
                class: "oa-chart-tick", direction: "rtl"
            }, fa(value)));
        }

        svg.appendChild(element("line", {
            x1: margin.left, y1: margin.top, x2: margin.left, y2: margin.top + plotHeight,
            class: "oa-chart-axis"
        }));
        svg.appendChild(element("line", {
            x1: margin.left, y1: margin.top + plotHeight,
            x2: width - margin.right, y2: margin.top + plotHeight,
            class: "oa-chart-axis"
        }));

        if (kind === "line") {
            const points = values.map((item, index) => `${x(index)},${y(item.averageScore)}`).join(" ");
            svg.appendChild(element("polyline", { points, class: "oa-chart-line" }));
        }

        values.forEach((item, index) => {
            const cx = kind === "bar"
                ? margin.left + (index + 0.5) * (plotWidth / values.length)
                : x(index);
            const cy = y(item.averageScore);
            const tooltip = `${item.label} — میانگین امتیاز: ${fa(item.averageScore)} — تعداد: ${fa(item.count)} نفر`;

            if (kind === "bar") {
                const band = plotWidth / values.length;
                const barWidth = Math.min(68, band * 0.52);
                const bar = element("rect", {
                    x: cx - barWidth / 2,
                    y: cy,
                    width: barWidth,
                    height: Math.max(1, margin.top + plotHeight - cy),
                    rx: 5,
                    class: "oa-chart-bar"
                });
                bar.appendChild(element("title", {}, tooltip));
                svg.appendChild(bar);
            } else {
                const point = element("circle", { cx, cy, r: 5, class: "oa-chart-point" });
                point.appendChild(element("title", {}, tooltip));
                svg.appendChild(point);
            }

            svg.appendChild(element("text", {
                x: cx, y: Math.max(15, cy - 10), "text-anchor": "middle",
                class: "oa-chart-value"
            }, fa(item.averageScore)));

            const labelLines = wrapLabel(item.label);
            const label = element("text", {
                x: cx, y: margin.top + plotHeight + 20,
                "text-anchor": "middle", class: "oa-chart-xlabel",
                direction: "rtl", "unicode-bidi": "plaintext"
            });
            labelLines.forEach((line, lineIndex) => {
                label.appendChild(element("tspan", {
                    x: cx, dy: lineIndex === 0 ? 0 : 14
                }, line));
            });
            svg.appendChild(label);

            svg.appendChild(element("text", {
                x: cx, y: margin.top + plotHeight + 66, "text-anchor": "middle",
                class: "oa-chart-tick", direction: "rtl"
            }, fa(item.count) + " نفر"));
        });

        container.replaceChildren(svg);
    }

    configs.forEach(config => {
        document.querySelectorAll(`[data-oa-chart="${config.key}"]`).forEach(container => {
            renderChart(container, data[config.key], config.kind, config.coded);
        });
    });
})();