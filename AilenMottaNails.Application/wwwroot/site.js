window.api = async (url, data = {}) => {
    const res = await fetch(url, {
        method: "POST",
        headers: {
            "Content-Type": "application/json",
            "X-CSRF-TOKEN": document.querySelector("meta[name=csrf]").content,
        },
        body: JSON.stringify(data),
    });
    const result = await res.json().catch(() => ({}));
    if (!res.ok) {
        const messages = {
            400: "Revisá los datos o recargá la página si cambiaste de sesión.",
            401: "Ingresá nuevamente para continuar.",
            403: "No tenés acceso a esta sección.",
            429: "Demasiados intentos. Esperá un minuto.",
        };
        throw new Error(result.error || messages[res.status] || "No se pudo completar la operación. Intentá de nuevo.");
    }
    return result;
};

(() => {
    const $ = selector => document.querySelector(selector);
    const all = selector => document.querySelectorAll(selector);
    const params = new URLSearchParams(location.search);
    const auth = $("#auth"), menu = $("#menu"), toggle = $("#toggle");
    const closeMenu = () => {
        menu.classList.remove("open");
        toggle.setAttribute("aria-expanded", "false");
    };
    toggle.onclick = () => toggle.setAttribute("aria-expanded", String(menu.classList.toggle("open")));
    menu.onclick = closeMenu;
    document.addEventListener("keydown", e => { if (e.key === "Escape") closeMenu(); });
    function active() {
        all("#menu a").forEach(a => a.classList.toggle("active", a.getAttribute("href") === location.pathname + (location.hash || (location.pathname === "/" ? "#inicio" : ""))));
    }
    active();
    window.addEventListener("hashchange",active);
    for (const button of all("[data-close]")) button.onclick = () => button.closest("dialog").close();
    for (const modal of all("dialog")) modal.addEventListener("click", event => {
        if(event.target !== modal) return;
        const r = modal.getBoundingClientRect();
        if (event.clientX < r.left || event.clientX > r.right || event.clientY < r.top || event.clientY > r.bottom) modal.close();
    });
    const modos = {
        registro: { titulo: "Crear cuenta", campos: ["nombre", "email", "clave"], enviar: "Crear cuenta" },
        ingresar: { titulo: "Ingresar", campos: ["email", "clave"], enviar: "Ingresar" },
        codigo: { titulo: "Confirmá tu correo", campos: ["email", "codigo"], enviar: "Confirmar", accion: "confirmar" },
        olvide: { titulo: "Recuperar contraseña", campos: ["email"], enviar: "Enviar código" },
        restablecer: { titulo: "Nueva contraseña", campos: ["email", "codigo", "clave"], enviar: "Guardar contraseña" },
        reenviar: { titulo: "Reenviar código", campos: ["email"], enviar: "Reenviar" },
    };
    function access(mode) {
        const modo = modos[mode] || modos.ingresar;
        const form = $("#auth form");
        form.dataset.action = modo.accion || mode;
        for (const field of all("#auth [data-field]")) {
            const on = modo.campos.includes(field.dataset.field);
            field.hidden = !on;
            const input = field.querySelector("input");
            input.disabled = !on;
            input.required = on;
        }
        form.elements.clave.autocomplete = mode === "ingresar" ? "current-password" : "new-password";
        $("#auth .error").textContent = "";
        $("#authTitle").textContent = modo.titulo;
        $("#auth [type=submit]").textContent = modo.enviar;
        const alta = $("#auth .switch button[data-auth='registro'], #auth .switch button[data-auth='ingresar']");
        const crear = mode === "registro";
        alta.previousElementSibling.textContent = crear ? "¿Ya tenés cuenta?" : "¿No tenés cuenta?";
        alta.textContent = crear ? "Ingresá" : "Registrate";
        alta.dataset.auth = crear ? "ingresar" : "registro";
        $("#auth [data-auth=reenviar]").hidden = mode !== "codigo" && mode !== "reenviar";
        $("#auth [data-auth=olvide]").hidden = mode === "olvide" || mode === "restablecer";
        auth.showModal();
        const primero = modo.campos[0];
        form.elements[primero].focus();
    }
    if (auth) {
        for (const button of all("[data-auth]")) button.onclick = () => access(button.dataset.auth);
        if(params.get("acceso") === "ingresar") access("ingresar");
        $("#auth form").onsubmit = async e => {
            e.preventDefault();
            const form = e.currentTarget;
            const submit = $("#auth [type=submit]");
            submit.disabled = true;
            try {
                const result = await api("/api/cuenta/" + form.dataset.action, Object.fromEntries(new FormData(form)));
                if (result.pendiente) {
                    access("codigo");
                    $("#auth .error").textContent = result.mensaje;
                    return;
                }
                if (result.enviado) {
                    access("restablecer");
                    $("#auth .error").textContent = result.mensaje;
                    return;
                }
                const next = new URL(params.get("volver") || location.pathname,location.origin);
                location.replace(next.origin === location.origin && next.protocol === location.protocol ? next.href : "/");
            } catch (error) { $("#auth .error").textContent = error.message; }
            finally { submit.disabled = false; }
        };
    }
    for (const button of all("[data-exit]")) button.onclick = async () => {
        try { await api("/api/cuenta/salir"); location.replace("/"); } catch(error) { alert(error.message); }
    };
    const player = $("#intro video");
    if (player) {
        $("#watch").onclick = () => { $("#intro").showModal(); player.play().catch(() => {}); };
        $("#intro").onclose = () => player.pause();
    }
    for (const btn of all("[data-filter]")) btn.onclick = () => {
        const filter = btn.dataset.filter;
        for (const other of all("[data-filter]")) other.setAttribute("aria-pressed", String(btn === other));
        for (const card of all(".course")) card.hidden = !(filter === "Todos" || card.dataset.level === filter || (filter === "Gratis" && card.dataset.price === "0"));
        $("#empty").hidden = Boolean($(".course:not([hidden])"));
    };
    const enroll = $("#enroll");
    if (enroll) enroll.onclick = async () => {
        if (auth) return access("registro");
        enroll.disabled = true;
        try {
            const cursoId = Number(enroll.dataset.course);
            const result = enroll.dataset.price === "0"
                ? await api(`/api/inscripciones/${cursoId}`)
                : await api("/api/pagos/comprar", {cursoId});
            location.assign(result.url);
        } catch(error) { $("#purchase-error").textContent = error.message; enroll.disabled = false; }
    };
})();
