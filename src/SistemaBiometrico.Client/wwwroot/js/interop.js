/*
 * TeleAccess - Browser Interop
 *
 * Funciones que dependen directamente del navegador:
 *
 * - Chart.js
 * - prompt()
 * - descarga de archivos
 */

window.teleAccessInterop = {
    activityChart: null,


    // ============================================================
    // DASHBOARD CHART
    // ============================================================

    renderActivityChart: function (
        canvasId,
        labels,
        exitosos,
        denegados
    ) {
        const canvas =
            document.getElementById(canvasId);

        if (!canvas) {
            return;
        }

        if (typeof Chart === "undefined") {
            console.error(
                "[TeleAccess] Chart.js no está disponible."
            );

            return;
        }

        /*
         * Si el gráfico ya existe y sigue utilizando el mismo
         * canvas, actualizamos únicamente sus datos.
         *
         * Esto evita parpadeos durante el auto-refresh.
         */
        if (
            this.activityChart
            &&
            this.activityChart.canvas === canvas
        ) {
            this.activityChart.data.labels =
                labels;

            this.activityChart.data.datasets[0].data =
                exitosos;

            this.activityChart.data.datasets[1].data =
                denegados;

            this.activityChart.update("none");

            return;
        }

        /*
         * Si Blazor reemplazó el canvas, destruimos
         * correctamente la instancia anterior.
         */
        if (this.activityChart) {
            this.activityChart.destroy();
            this.activityChart = null;
        }

        const ctx =
            canvas.getContext("2d");

        if (!ctx) {
            return;
        }

        const gradientPink =
            ctx.createLinearGradient(
                0,
                0,
                0,
                260
            );

        gradientPink.addColorStop(
            0,
            "rgba(233, 30, 99, 0.25)"
        );

        gradientPink.addColorStop(
            1,
            "rgba(233, 30, 99, 0.0)"
        );


        const gradientBlue =
            ctx.createLinearGradient(
                0,
                0,
                0,
                260
            );

        gradientBlue.addColorStop(
            0,
            "rgba(37, 99, 235, 0.20)"
        );

        gradientBlue.addColorStop(
            1,
            "rgba(37, 99, 235, 0.0)"
        );


        this.activityChart =
            new Chart(
                ctx,
                {
                    type:
                        "line",

                    data:
                    {
                        labels:
                            labels,

                        datasets:
                        [
                            {
                                label:
                                    "Accesos exitosos",

                                data:
                                    exitosos,

                                borderColor:
                                    "#E91E63",

                                backgroundColor:
                                    gradientPink,

                                borderWidth:
                                    2.5,

                                tension:
                                    0.35,

                                fill:
                                    true,

                                pointRadius:
                                    3,

                                pointBackgroundColor:
                                    "#E91E63"
                            },

                            {
                                label:
                                    "Accesos denegados",

                                data:
                                    denegados,

                                borderColor:
                                    "#2563EB",

                                backgroundColor:
                                    gradientBlue,

                                borderWidth:
                                    2.5,

                                tension:
                                    0.35,

                                fill:
                                    true,

                                pointRadius:
                                    3,

                                pointBackgroundColor:
                                    "#2563EB"
                            }
                        ]
                    },

                    options:
                    {
                        responsive:
                            true,

                        maintainAspectRatio:
                            false,

                        animation:
                            false,

                        interaction:
                        {
                            intersect:
                                false,

                            mode:
                                "index"
                        },

                        plugins:
                        {
                            legend:
                            {
                                position:
                                    "bottom",

                                labels:
                                {
                                    boxWidth:
                                        10,

                                    font:
                                    {
                                        size:
                                            12
                                    }
                                }
                            }
                        },

                        scales:
                        {
                            x:
                            {
                                grid:
                                {
                                    display:
                                        false
                                }
                            },

                            y:
                            {
                                beginAtZero:
                                    true,

                                ticks:
                                {
                                    precision:
                                        0
                                },

                                grid:
                                {
                                    color:
                                        "#F3F4F6"
                                }
                            }
                        }
                    }
                }
            );
    },


    // ============================================================
    // PROMPT
    // ============================================================

    prompt: function (message) {
        return window.prompt(message);
    },


    // ============================================================
    // TEXT FILE
    // ============================================================

    downloadFile: function (
        filename,
        content,
        mimeType
    ) {
        const blob =
            new Blob(
                [content],
                {
                    type:
                        mimeType
                        + ";charset=utf-8;"
                }
            );

        const url =
            URL.createObjectURL(blob);

        const a =
            document.createElement("a");

        a.href =
            url;

        a.download =
            filename;

        document.body.appendChild(a);

        a.click();

        document.body.removeChild(a);

        URL.revokeObjectURL(url);
    },


    // ============================================================
    // BINARY FILE
    // ============================================================

    downloadFileBytes: function (
        filename,
        base64Content,
        mimeType
    ) {
        const byteArray =
            Uint8Array.from(
                atob(base64Content),
                c => c.charCodeAt(0)
            );

        const blob =
            new Blob(
                [byteArray],
                {
                    type:
                        mimeType
                }
            );

        const url =
            URL.createObjectURL(blob);

        const a =
            document.createElement("a");

        a.href =
            url;

        a.download =
            filename;

        document.body.appendChild(a);

        a.click();

        document.body.removeChild(a);

        URL.revokeObjectURL(url);
    }
};
