(() => {
    const $ = selector => document.querySelector(selector);
    const all = selector => document.querySelectorAll(selector);
    const configure = (selector, submit) => {
        const form = $(selector);
        if (!form) return;
        form.onsubmit = async event => {
            event.preventDefault();
            const button = event.submitter || form.querySelector("[type=submit]");
            const error = form.querySelector(".error");
            error.textContent = "";
            if (button) button.disabled = true;
            try { await submit(form,form.elements); }
            catch (e) {
                error.textContent = e.message;
                if (button) button.disabled = false;
            }
        };
    };
    configure("#activate", async (_,fields) => {
        await api("/api/cuenta/activar",{clave:fields.clave.value});
        location.reload();
    });
    if ($("#settings")) {
        const show = () => {
            const selected = Array.from(all("[data-tab]")).find(s => "#"+s.id === location.hash) || $("#cursos");
            for (const section of all("[data-tab]")) section.hidden = selected !== section;
            for (const a of all(".admin .filters a")) a.classList.toggle("chosen", a.hash === "#"+selected.id);
        };
        window.addEventListener("hashchange",show);
        show();
        const domain = $("#settings [name=url]");
        domain.oninput = () => $("#webhook").textContent = (domain.value.replace(/\/+$/,"") || "https://tu-dominio")+"/api/pagos/webhook";
        domain.oninput();
        configure("#settings",async (_,fields) => {
            const file = fields.archivo.files[0];
            let firma = null;
            if (file) {
                if (file.size > 8000000 || !["image/png","image/jpeg","image/webp"].includes(file.type))
                    throw new Error("Elegí una imagen PNG, JPG o WebP de hasta 8 MB.");
                const img = await createImageBitmap(file);
                const size = Math.min(1,600/img.width,170/img.height);
                const canvas = document.createElement("canvas");
                canvas.width = Math.round(img.width*size);
                canvas.height = Math.round(img.height*size);
                canvas.getContext("2d").drawImage(img,0,0,canvas.width,canvas.height);
                img.close();
                firma = canvas.toDataURL("image/png");
            }
            await api("/api/admin/ajustes",{url:domain.value,instructor:fields.instructor.value,firma,quitar:fields.quitar?.checked ?? false});
            location.reload();
        });
    }
    if ($("#topics")) {
        $("#add").onclick = () => {
            $("#topics").append($("#template").content.cloneNode(true));
            $("#topics .topic:last-child input").focus();
        };
        $("#topics").onclick = event => {
            if (event.target.matches("[data-delete]") && confirm("¿Quitar esta clase?")) event.target.closest(".topic").remove();
        };
    }
    for (const button of all("[data-cover]")) button.onclick = () => $("#editor [name=imagen]").value = button.dataset.cover;
    configure("#editor",async (form,fields) => {
        const lecciones = $("#topics") ? Array.from(all(".topic"), topic => {
            const l = topic.elements;
            return {titulo:l.tema.value, texto:l.texto.value, video:l.video.value, duracion:Number(l.duracion.value), pdf:l.pdf.value};
        }) : null;
        await api("/api/admin/curso",{
            id:Number(form.dataset.id), version:form.dataset.version,
            titulo:fields.titulo.value,descripcion:fields.descripcion.value,imagen:fields.imagen.value,
            nivel:fields.nivel.value,precio:Number(fields.precio.value),publicado:fields.publicado.checked,lecciones
        });
        location.assign("/administracion");
    });
})();
