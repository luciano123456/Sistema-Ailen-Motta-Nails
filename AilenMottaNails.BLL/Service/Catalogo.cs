using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.EntityFrameworkCore;

namespace AilenMottaNails.BLL.Service;

public static class Catalogo
{
    public static async Task Inicializar(AcademiaDb db)
    {
        if (await db.Ajustes.AnyAsync()) return;
        db.Ajustes.Add(new Ajustes());
        db.Cursos.AddRange(
            new Curso {
                Publicado = true, Titulo = "Manicura rusa desde cero", Nivel = "Inicial", Imagen = "/rusa.webp",
                Descripcion = "Una primera mirada a la técnica en seco. Aprendé a observar la uña, organizar tu mesa y reconocer una terminación prolija antes de empezar la práctica supervisada.",
                Lecciones = [
                    new() { Orden = 1, Titulo = "La técnica en seco", Duracion = 18, Video = "/intro.mp4",
                        Texto = "La manicura rusa se caracteriza por el trabajo en seco y de precisión alrededor de la uña. A diferencia del remojo tradicional, se observa la superficie sin hidratarla antes. Mirá la presentación y prestá atención al reflejo de luz y al contorno del color.\n\nEsta introducción es teórica. El torno requiere formación práctica supervisada. Nunca cortes piel viva ni trabajes sobre una zona irritada o lastimada." },
                    new() { Orden = 2, Titulo = "Prepará tu mesa de trabajo", Pdf = "/guia.pdf",
                        Texto = "Separá los elementos limpios de los usados. Prepará buena iluminación, ventilación y soporte para ambas manos. Higienizá tus manos y las superficies antes de empezar. Usá descartables nuevos con cada clienta e instrumental debidamente esterilizado.\n\nAbrí la guía y usala para armar tu propia lista de control. Si ves inflamación, dolor, heridas o cambios de color inexplicables, no hagas el servicio y recomendá una consulta profesional." },
                    new() { Orden = 3, Titulo = "Ejercicio de observación",
                        Texto = "Practicá sobre un tip de exhibición, sin trabajar en una persona. Con una luz alargada, observá el reflejo desde arriba, de perfil y de frente. Un reflejo que se interrumpe puede indicar una irregularidad.\n\nSacá una foto en cada ángulo y anotá: ¿el contorno es simétrico?, ¿hay acumulación de producto en los laterales?, ¿la línea de luz es continua? Guardá tus fotos para comparar con el próximo ejercicio. Esta constancia acredita el recorrido introductorio, no una habilitación profesional." }
                ]
            },
            Ejemplo("Esmaltado perfecto", "Intermedio", "/color.webp", 38900,
                "Trabajá la precisión del color y los bordes parejos, desde la elección del pincel hasta el brillo final.",
                "Lectura de la superficie", "Control del pincel", "Laterales y contorno", "Terminación y brillo"),
            Ejemplo("Nivelación con gel", "Avanzado", "/gel.webp", 49500,
                "Estudiá cómo se distribuye el gel y aprendé a leer la arquitectura de cada uña por su perfil y su reflejo.",
                "Arquitectura de la uña", "Viscosidad y elección del gel", "Puntos de tensión", "Control del reflejo", "Correcciones"),
            Ejemplo("Francesita de salón", "Intermedio", "/french.webp", 25900,
                "Diseñá una sonrisa equilibrada, adaptada al largo y a la forma de cada uña.",
                "Proporciones", "Diseño de la sonrisa", "Simetría en el set")
        );
        await db.SaveChangesAsync();
    }

    static Curso Ejemplo(string titulo, string nivel, string imagen, int precio, string descripcion, params string[] temario) =>
        new() { Titulo = titulo, Nivel = nivel, Imagen = imagen, Precio = precio, Descripcion = descripcion,
            Publicado = true, Muestra = true,
            Lecciones = temario.Select((t, i) => new Leccion { Titulo = t, Orden = i + 1 }).ToList() };

    public static string Precio(int precio) => precio == 0 ? "Gratis" :
        $"$ {precio.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("es-AR"))}";
}
