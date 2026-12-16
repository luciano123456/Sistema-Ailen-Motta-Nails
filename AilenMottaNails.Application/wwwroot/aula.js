(() => {
    const panel = document.querySelector("[data-panel]");
    if (panel) {
        const aviso = panel.querySelector("[data-verificacion]");
        const reintentar = aviso.querySelector("button");
        const botones = panel.querySelectorAll("[data-pago]");
        async function verificar(pagoId) {
            botones.forEach(b => b.disabled = true);
            reintentar.hidden = true;
            aviso.hidden = false;
            aviso.querySelector("span").textContent = "Estamos verificando tu pago con Mercado Pago…";
            try {
                await window.api("/api/pagos/verificar", { pagoId });
                // Volver a consultar las inscripciones y descartar los parámetros de retorno.
                location.replace("/mis-cursos");
            } catch (error) {
                aviso.querySelector("span").textContent = error.message;
                reintentar.hidden = false;
                reintentar.onclick = () => verificar(pagoId);
                botones.forEach(b => b.disabled = false);
            }
        }
        botones.forEach(b => b.addEventListener("click", () => {
            verificar(b.dataset.pago);
            aviso.scrollIntoView({ block: "center" });
        }));
        const id = new URLSearchParams(location.search).get("payment_id");
        if (id && id !== "null") verificar(id);
    }

    document.querySelector("[data-imprimir]")?.addEventListener("click", () => window.print());

    const aula = document.querySelector("[data-aula]");
    if (!aula) return;
    const cursoId = Number(aula.dataset.curso);
    const leccionId = Number(aula.dataset.leccion);
    const video = aula.querySelector("video");
    const completar = aula.querySelector("[data-completar]");
    const pdf = aula.querySelector("[data-pdf]");
    const error = aula.querySelector("[data-error]");
    const barra = aula.querySelector("[data-barra]");
    let finalizando = false;

    function informar(mensaje) {
        error.hidden = !mensaje;
        error.textContent = mensaje;
    }

    // Serializar los cambios de esta clase para no pisar un latido con una apertura o un cierre.
    let cola = Promise.resolve();
    function enviar(accion, datos = {}) {
        const pedido = cola.then(async () => {
            const estado = await window.api(`/api/aula/${accion}`, { cursoId, leccionId, ...datos });
            if (accion === "completar") return estado;
            if (completar) completar.disabled = finalizando || !estado.lista;
            if (barra) {
                barra.value = estado.segundos;
                aula.querySelector("[data-visto]").textContent =
                    `${Math.floor(100 * estado.segundos / barra.max)} % visto`;
            }
            return estado;
        });
        cola = pedido.catch(e => informar(e.message));
        return pedido;
    }

    if (video) {
        const fallo = () => informar("No pudimos cargar el video. Revisá tu conexión y recargá la página.");
        video.addEventListener("play", () => video.removeAttribute("poster"), { once: true });
        video.addEventListener("error", fallo);
        if (video.error) fallo();
    }
    if (video && completar) {
        let maximo = Number(aula.dataset.segundos);
        let intervalo;
        function reanudar() {
            if (maximo > 0 && maximo < video.duration) {
                video.removeAttribute("poster");
                video.currentTime = maximo;
            }
        }
        if (video.readyState >= 1) reanudar();
        else video.addEventListener("loadedmetadata", reanudar, { once: true });

        video.addEventListener("seeking", () => {
            if (video.currentTime > maximo + 0.2) video.currentTime = maximo;
        });
        video.addEventListener("timeupdate", () => {
            if (!video.seeking) maximo = Math.max(maximo, video.currentTime);
        });
        video.addEventListener("ratechange", () => {
            if (video.playbackRate > 1) video.playbackRate = 1;
        });

        async function guardar(inicio = false) {
            if (finalizando) return;
            const segundos = video.ended ? Math.ceil(video.currentTime) : Math.floor(video.currentTime);
            try {
                const estado = await enviar("progreso", { segundos, inicio });
                if (!inicio && segundos > estado.segundos + 1 && estado.segundos < barra.max) {
                    maximo = estado.segundos;
                    if (video.currentTime > maximo) video.currentTime = maximo;
                    informar("Volvimos al último punto guardado. Seguí mirando desde ahí.");
                }
            } catch {
                video.pause();
            }
        }
        video.addEventListener("play", () => {
            informar("");
            guardar(true);
            clearInterval(intervalo);
            intervalo = setInterval(guardar, 5000);
        });
        video.addEventListener("pause", () => {
            clearInterval(intervalo);
            if (!pdf?.disabled) guardar();
        });
        video.addEventListener("ended", () => {
            clearInterval(intervalo);
            // En clips cortos, el último segundo puede no haberse cumplido aún en el servidor.
            setTimeout(() => {
                if (video.ended && barra.value < Math.ceil(barra.max * 0.9)) guardar();
            }, 1100);
        });
        document.addEventListener("visibilitychange", () => {
            if (document.hidden && !video.paused) guardar();
        });
        pdf?.addEventListener("click", () => {
            if (!video.paused) {
                video.pause();
                guardar();
            }
        });
    }

    pdf?.addEventListener("click", async () => {
        const ventana = window.open("about:blank", "_blank");
        if (!ventana) {
            informar("Permití las ventanas emergentes para abrir el PDF.");
            return;
        }
        ventana.opener = null;
        pdf.disabled = true;
        informar("");
        try {
            const estado = await enviar("pdf");
            ventana.location.replace(estado.url);
            aula.querySelector("[data-material]").textContent = "PDF abierto";
        } catch {
            ventana.close();
        } finally {
            pdf.disabled = false;
        }
    });

    completar?.addEventListener("click", async () => {
        finalizando = true;
        completar.disabled = true;
        if (pdf) pdf.disabled = true;
        video?.pause();
        informar("");
        try {
            const estado = await enviar("completar");
            location.assign(estado.destino);
        } catch {
            finalizando = false;
            completar.disabled = false;
            if (pdf) pdf.disabled = false;
        }
    });
})();
