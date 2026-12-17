(() => {
    if (document.body.dataset.editor !== "1" || window.parent === window) return;
    const origen = location.origin;
    const fotos = ["/manicura.webp", "/french.webp", "/rusa.webp", "/gel.webp", "/color.webp"];
    const iconos = ["monitor-play", "clock-3", "award", "shield-check", "book-open", "laptop", "sparkles", "star", "heart", "medal", "graduation-cap", "badge-check", "infinity", "users", "video", "lock", "plus"];
    const secciones = ["portada", "ventajas", "cursos", "sobre", "faq", "marca", "pie"];

    const html = texto => String(texto ?? "")
        .replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;")
        .replace(/\r\n/g, "\n").replace(/\r/g, "\n").replace(/\n/g, "<br>")
        .replace(/\*([^*\n]{1,120})\*/g, "<em>$1</em>");

    const poner = (campo, valor, rico) => {
        for (const nodo of document.querySelectorAll(`[data-campo="${campo}"]`)) {
            if (rico) nodo.innerHTML = html(valor);
            else nodo.textContent = valor ?? "";
        }
    };

    const imagen = url => {
        if (fotos.includes(url)) return url;
        try {
            const destino = new URL(url);
            if (destino.protocol === "https:" && !destino.username && !destino.password) return destino.href;
        } catch { /* una ruta local desconocida no se muestra */ }
        return "";
    };

    const icono = id => {
        const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
        svg.setAttribute("class", "icon");
        svg.setAttribute("aria-hidden", "true");
        const use = document.createElementNS("http://www.w3.org/2000/svg", "use");
        use.setAttribute("href", "/icons.svg#" + (iconos.includes(id) ? id : "sparkles"));
        svg.append(use);
        return svg;
    };

    const ver = (seccion, visible) => {
        const nodo = document.querySelector(`[data-seccion="${seccion}"]`);
        if (nodo) nodo.hidden = !visible;
    };

    const pintar = sitio => {
        if (!sitio || typeof sitio !== "object") return;
        const ricos = ["portadaTitulo", "cursosTitulo", "sobreTitulo", "faqTitulo"];
        for (const [campo, valor] of Object.entries(sitio)) {
            if (typeof valor !== "string") continue;
            poner(campo, valor, ricos.includes(campo));
        }
        ver("portada", sitio.portadaVisible !== false);
        ver("ventajas", sitio.ventajasVisible !== false);
        ver("cursos", sitio.cursosVisible !== false);
        ver("sobre", sitio.sobreVisible !== false);
        ver("faq", sitio.faqVisible !== false);
        const contacto = document.querySelector('[data-campo="pieContacto"]');
        if (contacto) contacto.hidden = !String(sitio.pieContacto || "").trim();
        const portada = imagen(sitio.portadaImagen);
        const sobre = imagen(sitio.sobreImagen);
        for (const img of document.querySelectorAll('[data-imagen="portada"]')) if (portada) { img.src = portada; img.alt = sitio.portadaAlt || ""; }
        for (const img of document.querySelectorAll('[data-imagen="sobre"]')) if (sobre) { img.src = sobre; img.alt = sitio.sobreAlt || ""; }
        const video = document.querySelector("[data-video]");
        if (video) {
            const fuente = sitio.video === "/intro.mp4" || imagen(sitio.video) ? sitio.video : "";
            if (fuente && (fuente === "/intro.mp4" || fuente.startsWith("https:"))) video.src = fuente;
            if (portada) video.poster = portada;
            if (sitio.videoEtiqueta) video.setAttribute("aria-label", sitio.videoEtiqueta);
        }
        const lista = document.querySelector("#ventajas-lista");
        if (lista && Array.isArray(sitio.ventajas)) {
            lista.replaceChildren();
            for (const ventaja of sitio.ventajas.filter(v => v && v.visible !== false)) {
                const item = document.createElement("div");
                const texto = document.createElement("div");
                const fuerte = document.createElement("strong");
                const chico = document.createElement("small");
                fuerte.textContent = ventaja.titulo || "";
                chico.textContent = ventaja.texto || "";
                texto.append(fuerte, chico);
                item.append(icono(ventaja.icono), texto);
                lista.append(item);
            }
        }
        const faq = document.querySelector("#preguntas");
        if (faq && Array.isArray(sitio.preguntas)) {
            faq.querySelectorAll("details").forEach(nodo => nodo.remove());
            for (const pregunta of sitio.preguntas.filter(p => p && p.visible !== false)) {
                const bloque = document.createElement("details");
                const summary = document.createElement("summary");
                const parrafo = document.createElement("p");
                summary.append(document.createTextNode(pregunta.pregunta || ""), icono("plus"));
                parrafo.textContent = pregunta.respuesta || "";
                bloque.append(summary, parrafo);
                faq.append(bloque);
            }
        }
        const padre = document.querySelector("#bloques");
        if (padre) {
            const peso = { cursos: Number(sitio.ordenCursos) || 1, sobre: Number(sitio.ordenSobre) || 2, faq: Number(sitio.ordenFaq) || 3 };
            [...padre.children].sort((a, b) => (peso[a.dataset.seccion] || 0) - (peso[b.dataset.seccion] || 0)).forEach(nodo => padre.append(nodo));
        }
    };

    document.addEventListener("click", event => {
        const zona = event.target.closest("[data-seccion]");
        if (zona && secciones.includes(zona.dataset.seccion))
            window.parent.postMessage({ tipo: "elegir", seccion: zona.dataset.seccion }, origen);
        const enlace = event.target.closest("a");
        if (!enlace) return;
        const url = new URL(enlace.href, origen);
        if (url.origin !== origen || url.pathname !== "/") event.preventDefault();
    }, true);

    window.addEventListener("message", event => {
        if (event.origin !== origen || !event.data) return;
        if (event.data.tipo === "pintar") pintar(event.data.sitio);
        if (event.data.tipo === "elegir" && secciones.includes(event.data.seccion)) {
            document.querySelectorAll("[data-seccion]").forEach(nodo => nodo.classList.toggle("elegida", nodo.dataset.seccion === event.data.seccion));
            document.querySelector(`[data-seccion="${event.data.seccion}"]`)?.scrollIntoView({ block: "center" });
        }
    });
    window.parent.postMessage({ tipo: "listo" }, origen);
})();
