/* wwwroot/js/interop.js
   Interop mínimo necesario para funciones que dependen del navegador y no
   tienen equivalente nativo en Blazor: renderizar el gráfico con Chart.js
   (idéntico a static/js/dashboard.js) y disparar la descarga de archivos
   (idéntico a la exportación CSV de static/js/security.js). Todo el resto
   de la lógica que antes vivía en JS (sidebar, dropdown, reloj, filtros,
   formularios, simulación de cámara) ahora vive en C# dentro de los
   componentes Razor. */

   //--CÓDIGO ANTERIOR--
// window.teleAccessInterop = {
//     activityChart: null,

//     renderActivityChart: function (canvasId, labels, exitosos, denegados) {
//         const ctx = document.getElementById(canvasId).getContext("2d");

//         const gradientPink = ctx.createLinearGradient(0, 0, 0, 260);
//         gradientPink.addColorStop(0, "rgba(233, 30, 99, 0.25)");
//         gradientPink.addColorStop(1, "rgba(233, 30, 99, 0.0)");

//         const gradientBlue = ctx.createLinearGradient(0, 0, 0, 260);
//         gradientBlue.addColorStop(0, "rgba(37, 99, 235, 0.2)");
//         gradientBlue.addColorStop(1, "rgba(37, 99, 235, 0.0)");

//         if (this.activityChart) this.activityChart.destroy();

//         this.activityChart = new Chart(ctx, {
//             type: "line",
//             data: {
//                 labels: labels,
//                 datasets: [
//                     {
//                         label: "Accesos exitosos",
//                         data: exitosos,
//                         borderColor: "#E91E63",
//                         backgroundColor: gradientPink,
//                         borderWidth: 2.5,
//                         tension: 0.35,
//                         fill: true,
//                         pointRadius: 3,
//                         pointBackgroundColor: "#E91E63"
//                     },
//                     {
//                         label: "Accesos denegados",
//                         data: denegados,
//                         borderColor: "#2563EB",
//                         backgroundColor: gradientBlue,
//                         borderWidth: 2.5,
//                         tension: 0.35,
//                         fill: true,
//                         pointRadius: 3,
//                         pointBackgroundColor: "#2563EB"
//                     }
//                 ]
//             },
//             options: {
//                 responsive: true,
//                 maintainAspectRatio: false,
//                 plugins: {
//                     legend: { position: "bottom", labels: { boxWidth: 10, font: { size: 12 } } }
//                 },
//                 scales: {
//                     x: { grid: { display: false } },
//                     y: { beginAtZero: true, grid: { color: "#F3F4F6" } }
//                 }
//             }
//         });
//     },

//     // Igual que el prompt() del navegador que usaba static/js/security.js
//     // para pedir nombre/documento al añadir una persona.
//     prompt: function (message) {
//         return window.prompt(message);
//     },

//     downloadFile: function (filename, content, mimeType) {
//         const blob = new Blob([content], { type: mimeType + ";charset=utf-8;" });
//         const url = URL.createObjectURL(blob);
//         const a = document.createElement("a");
//         a.href = url;
//         a.download = filename;
//         a.click();
//         URL.revokeObjectURL(url);
//     }
// };

// // Agregar al objeto window.teleAccessInterop existente:
// downloadFileBytes: function (filename, base64Content, mimeType) {
//     const byteArray = Uint8Array.from(atob(base64Content), c => c.charCodeAt(0));
//     const blob = new Blob([byteArray], { type: mimeType });
//     const url = URL.createObjectURL(blob);
//     const a = document.createElement("a");
//     a.href = url;
//     a.download = filename;
//     document.body.appendChild(a);
//     a.click();
//     document.body.removeChild(a);
//     URL.revokeObjectURL(url);
// }

/* wwwroot/js/interop.js
   Interop mínimo necesario para funciones que dependen del navegador y no
   tienen equivalente nativo en Blazor: renderizar el gráfico con Chart.js
   (idéntico a static/js/dashboard.js) y disparar la descarga de archivos.
   Todo el resto de la lógica que antes vivía en JS (sidebar, dropdown, reloj,
   filtros, formularios, simulación de cámara) ahora vive en C# dentro de los
   componentes Razor. */

window.teleAccessInterop = {
    activityChart: null,

    renderActivityChart: function (canvasId, labels, exitosos, denegados) {
        const canvas = document.getElementById(canvasId);
        if (!canvas) return;

        const ctx = canvas.getContext("2d");

        const gradientPink = ctx.createLinearGradient(0, 0, 0, 260);
        gradientPink.addColorStop(0, "rgba(233, 30, 99, 0.25)");
        gradientPink.addColorStop(1, "rgba(233, 30, 99, 0.0)");

        const gradientBlue = ctx.createLinearGradient(0, 0, 0, 260);
        gradientBlue.addColorStop(0, "rgba(37, 99, 235, 0.2)");
        gradientBlue.addColorStop(1, "rgba(37, 99, 235, 0.0)");

        if (this.activityChart) {
            this.activityChart.destroy();
        }

        this.activityChart = new Chart(ctx, {
            type: "line",
            data: {
                labels: labels,
                datasets: [
                    {
                        label: "Accesos exitosos",
                        data: exitosos,
                        borderColor: "#E91E63",
                        backgroundColor: gradientPink,
                        borderWidth: 2.5,
                        tension: 0.35,
                        fill: true,
                        pointRadius: 3,
                        pointBackgroundColor: "#E91E63"
                    },
                    {
                        label: "Accesos denegados",
                        data: denegados,
                        borderColor: "#2563EB",
                        backgroundColor: gradientBlue,
                        borderWidth: 2.5,
                        tension: 0.35,
                        fill: true,
                        pointRadius: 3,
                        pointBackgroundColor: "#2563EB"
                    }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: {
                    legend: { position: "bottom", labels: { boxWidth: 10, font: { size: 12 } } }
                },
                scales: {
                    x: { grid: { display: false } },
                    y: { beginAtZero: true, grid: { color: "#F3F4F6" } }
                }
            }
        });
    },

    prompt: function (message) {
        return window.prompt(message);
    },

    downloadFile: function (filename, content, mimeType) {
        const blob = new Blob([content], { type: mimeType + ";charset=utf-8;" });
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = filename;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
    },

    downloadFileBytes: function (filename, base64Content, mimeType) {
        const byteArray = Uint8Array.from(atob(base64Content), c => c.charCodeAt(0));
        const blob = new Blob([byteArray], { type: mimeType });
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = filename;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
    }
};