window.pmsCharts = window.pmsCharts || {};

function destroyIfExists(id) {
    if (window.pmsCharts[id]) {
        window.pmsCharts[id].destroy();
        delete window.pmsCharts[id];
    }
}

window.renderBarChart = function (canvasId, labels, series) {
    destroyIfExists(canvasId);
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    window.pmsCharts[canvasId] = new Chart(ctx, {
        type: 'bar',
        data: {
            labels: labels,
            datasets: series.map(s => ({
                label: s.name,
                data: s.values,
                backgroundColor: s.color,
                borderRadius: 4
            }))
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: { legend: { labels: { color: '#1c2430' } } },
            scales: {
                x: { ticks: { color: '#4b5a70' }, grid: { color: '#e1e6ee' } },
                y: { ticks: { color: '#4b5a70' }, grid: { color: '#e1e6ee' }, beginAtZero: true }
            }
        }
    });
};

window.renderLineChart = function (canvasId, labels, series) {
    destroyIfExists(canvasId);
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    window.pmsCharts[canvasId] = new Chart(ctx, {
        type: 'line',
        data: {
            labels: labels,
            datasets: series.map(s => ({
                label: s.name,
                data: s.values,
                borderColor: s.color,
                backgroundColor: s.color,
                borderDash: s.dashed ? [6, 4] : [],
                tension: 0.25,
                pointRadius: 3
            }))
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: { legend: { labels: { color: '#1c2430' } } },
            scales: {
                x: { ticks: { color: '#4b5a70' }, grid: { color: '#e1e6ee' } },
                y: { ticks: { color: '#4b5a70' }, grid: { color: '#e1e6ee' }, beginAtZero: true }
            }
        }
    });
};

window.renderColoredBarChart = function (canvasId, labels, values, colors, seriesName) {
    destroyIfExists(canvasId);
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    window.pmsCharts[canvasId] = new Chart(ctx, {
        type: 'bar',
        data: {
            labels: labels,
            datasets: [{ label: seriesName || 'Value', data: values, backgroundColor: colors, borderRadius: 4 }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: { legend: { display: false } },
            scales: {
                x: { ticks: { color: '#4b5a70' }, grid: { color: '#e1e6ee' } },
                y: { ticks: { color: '#4b5a70' }, grid: { color: '#e1e6ee' }, beginAtZero: true }
            }
        }
    });
};

window.renderPieChart = function (canvasId, labels, values, colors) {
    destroyIfExists(canvasId);
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    const dataset = { data: values };
    if (colors && colors.length) dataset.backgroundColor = colors;
    window.pmsCharts[canvasId] = new Chart(ctx, {
        type: 'pie',
        data: { labels: labels, datasets: [dataset] },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: { legend: { position: 'bottom', labels: { color: '#1c2430' } } }
        }
    });
};

window.renderDoughnutChart = function (canvasId, labels, values, colors) {
    destroyIfExists(canvasId);
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    window.pmsCharts[canvasId] = new Chart(ctx, {
        type: 'doughnut',
        data: { labels: labels, datasets: [{ data: values, backgroundColor: colors }] },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            cutout: '65%',
            plugins: { legend: { position: 'bottom', labels: { color: '#1c2430' } } }
        }
    });
};

window.downloadChartImage = function (canvasId, fileName) {
    const canvas = document.getElementById(canvasId);
    if (!canvas) return;
    const link = document.createElement('a');
    link.download = fileName;
    link.href = canvas.toDataURL('image/png');
    link.click();
};
