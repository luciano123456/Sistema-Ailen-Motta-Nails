(() => {
    const form = document.querySelector("#sitio");
    const frame = document.querySelector("#vista");
    const nodo = document.querySelector("#sitio-datos");
    const error = document.querySelector("#sitio-error");
    const paneles = ["portada", "ventajas", "cursos", "sobre", "faq", "marca", "pie", "ficha"];
    if (!form || !frame || !nodo) return;
    const base = JSON.parse(nodo.textContent);
    let actual = "portada";
    let timer = 0;

    const documento = () => {
        const datos = structuredClone(base);
        for (const el of form.elements) {
            if (!el.name || el.closest(".bloque-item")) continue;
            datos[el.name] = el.type === "checkbox" ? el.checked : el.value;
        }
        const claves = [...document.querySelectorAll("#orden [data-bloque]")].map(n => n.dataset.bloque);
        datos.ordenCursos = claves.indexOf("cursos") + 1;
        datos.ordenSobre = claves.indexOf("sobre") + 1;
        datos.ordenFaq = claves.indexOf("faq") + 1;
        datos.ventajas = [...form.querySelectorAll(".ventaja")].map(item => ({
            icono: item.querySelector("[name=icono]").value,
            titulo: item.querySelector("[name=titulo]").value,
            texto: item.querySelector("[name=texto]").value,
            visible: item.querySelector("[name=visible]").checked
        }));
        datos.preguntas = [...form.querySelectorAll(".pregunta")].map(item => ({
            pregunta: item.querySelector("[name=pregunta]").value,
            respuesta: item.querySelector("[name=respuesta]").value,
            visible: item.querySelector("[name=visible]").checked
        }));
        return datos;
    };

    const pintar = () => frame.contentWindow?.postMessage({ tipo: "pintar", sitio: documento() }, location.origin);

    const mostrar = (id, avisar = true) => {
        if (!paneles.includes(id)) return;
        actual = id;
        for (const seccion of form.querySelectorAll("[data-panel]")) seccion.hidden = seccion.dataset.panel !== id;
        for (const boton of document.querySelectorAll(".inspector-nav button"))
            boton.setAttribute("aria-selected", String(boton.dataset.panel === id));
        if (avisar) frame.contentWindow?.postMessage({ tipo: "elegir", seccion: id }, location.origin);
    };

    const mover = (fila, arriba) => {
        const lista = fila.parentElement;
        const hermano = arriba ? fila.previousElementSibling : fila.nextElementSibling;
        if (!hermano?.matches("[data-bloque], .bloque-item")) return;
        lista.insertBefore(arriba ? fila : hermano, arriba ? hermano : fila);
        pintar();
    };

    document.querySelector(".inspector-nav").onclick = event => {
        const boton = event.target.closest("[data-panel]");
        if (boton) mostrar(boton.dataset.panel);
    };
    for (const boton of document.querySelectorAll("[data-device]")) boton.onclick = () => {
        document.querySelector(".visor").dataset.device = boton.dataset.device;
        for (const otro of document.querySelectorAll("[data-device]")) {
            const on = otro === boton;
            otro.classList.toggle("is-on", on);
            otro.setAttribute("aria-pressed", String(on));
        }
    };
    const alMover = event => {
        const fila = event.target.closest("[data-bloque], .bloque-item");
        if (!fila) return;
        if (event.target.matches("[data-subir]")) mover(fila, true);
        if (event.target.matches("[data-bajar]")) mover(fila, false);
        if (event.target.matches("[data-quitar]") && fila.classList.contains("bloque-item") && confirm("¿Quitar este bloque?")) {
            fila.remove();
            pintar();
        }
    };
    form.addEventListener("click", event => {
        const foto = event.target.closest("[data-foto]");
        if (foto && form.elements[foto.dataset.destino]) {
            form.elements[foto.dataset.destino].value = foto.dataset.foto;
            pintar();
            return;
        }
        alMover(event);
    });
    document.querySelector("#orden").addEventListener("click", alMover);
    form.addEventListener("input", () => { clearTimeout(timer); timer = setTimeout(pintar, 60); });
    document.querySelector("#agregar-ventaja").onclick = () => {
        if (form.querySelectorAll(".ventaja").length >= 8) { error.textContent = "Podés mostrar hasta 8 ventajas."; return; }
        document.querySelector("#ventajas-editor").append(document.querySelector("#plantilla-ventaja").content.cloneNode(true));
        error.textContent = "";
        pintar();
    };
    document.querySelector("#agregar-pregunta").onclick = () => {
        if (form.querySelectorAll(".pregunta").length >= 30) { error.textContent = "Podés cargar hasta 30 preguntas."; return; }
        document.querySelector("#preguntas-editor").append(document.querySelector("#plantilla-pregunta").content.cloneNode(true));
        error.textContent = "";
        pintar();
    };
    const botones = () => [document.querySelector("#guardar"), document.querySelector("#guardar-arriba")];
    const guardar = async () => {
        if (document.querySelector("#guardar").disabled) return;
        for (const boton of botones()) boton.disabled = true;
        const abiertos = [...form.querySelectorAll("[data-panel]")];
        for (const panel of abiertos) panel.hidden = false;
        const malo = form.querySelector(":invalid");
        for (const panel of abiertos) panel.hidden = panel.dataset.panel !== actual;
        if (malo) {
            mostrar(malo.closest("[data-panel]")?.dataset.panel || actual, false);
            error.textContent = "Revisá los campos marcados.";
            for (const boton of botones()) boton.disabled = false;
            form.reportValidity();
            return;
        }
        error.textContent = "";
        try {
            await api("/api/admin/sitio", documento());
            location.reload();
        } catch (e) {
            error.textContent = e.message;
            for (const boton of botones()) boton.disabled = false;
        }
    };
    form.onsubmit = event => { event.preventDefault(); guardar(); };
    document.querySelector("#guardar-arriba").onclick = () => form.requestSubmit();
    frame.addEventListener("load", pintar);
    window.addEventListener("message", event => {
        if (event.origin !== location.origin || !event.data) return;
        if (event.data.tipo === "listo") pintar();
        if (event.data.tipo === "elegir") mostrar(event.data.seccion, false);
    });
    mostrar("portada", false);
    pintar();
})();