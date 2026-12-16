# Mercado Pago Argentina · Checkout Pro

## Puesta en marcha

1. Creá una aplicación de Checkout Pro en [Tus integraciones](https://www.mercadopago.com.ar/developers/panel/app). Usá la cuenta vendedora que recibirá los pesos argentinos.
2. En la administración de la academia guardá la URL HTTPS pública del sitio, por ejemplo `https://academia.example`. No agregues parámetros, fragmentos ni la ruta de retorno. El servidor no arma enlaces a partir del encabezado `Host`.
3. En **Webhooks**, registrá `https://academia.example/api/pagos/webhook` en el ambiente correspondiente y seleccioná **Pagos** (`payment`). Copiá la firma secreta generada para esa aplicación. No uses IPN. La preferencia también indica la URL del webhook con `?source_news=webhooks`.
4. Configurá en el servidor `MP_ACCESS_TOKEN` (Access Token del vendedor, no la Public Key) y `MP_WEBHOOK_SECRET` (firma secreta). Usá el gestor de secretos del entorno; no los guardes en Git, en JavaScript ni en los registros. Reiniciá la aplicación si cambiaste variables de entorno.
5. Verificá que el proxy conserve la query y los encabezados `x-request-id` y `x-signature`, permita los POST de Mercado Pago y que el reloj del servidor esté sincronizado. La API usa `AddHttpClient()` y el `AcademiaDb` existente. No requiere SDK ni registros de servicios adicionales.

Separá credenciales, URLs y bases de pruebas y producción. Las credenciales `TEST-` sólo admiten cobros con `live_mode=false`; las productivas requieren `live_mode=true`. Usá el `init_point` provisto por Checkout Pro también para las pruebas. Sin credenciales, firma o URL HTTPS no se inicia una compra.

## Contrato con la interfaz

- Con la sesión JWT vigente y el encabezado antifalsificación `X-CSRF-TOKEN`, enviá `POST /api/pagos/comprar` con JSON `{"cursoId":2}`. Redirigí a la `url` de la respuesta. El precio se toma del curso en pesos enteros, no en centavos. No se venden muestras, cursos ocultos, gratuitos ni cursos a los que la alumna ya tiene acceso.
- El retorno apunta a `/mis-cursos`. Si Mercado Pago agrega `?payment_id=901`, enviá `POST /api/pagos/verificar` con `{"pagoId":"901"}` y las mismas protecciones. Devuelve `{"estado":"approved"}` o el estado conciliado. Actualizá el panel desde el servidor. Nunca uses `status`, `collection_status` ni el ID de la URL para habilitar el curso por sí solos.
- `POST /api/pagos/webhook` no requiere sesión ni antifalsificación. Valida HMAC-SHA256 sobre `id:{data.id};request-id:{x-request-id};ts:{ts};` con comparación de tiempo constante y tolerancia de ±5 minutos (segundos o milisegundos Unix). El ID es el de la query firmada, no el del cuerpo.

## Conciliación y auditoría

Ambas vías consultan `GET https://api.mercadopago.com/v1/payments/{id}` con el token del servidor. Se comprueban el ID, ambiente, referencia, preferencia registrada, importe original y moneda `ARS`; en la verificación manual también se exige la cuenta compradora. Un cambio posterior del precio del curso no modifica el importe pactado.

Cada cambio queda en `Registros` como `pago.<estado>`, con usuario, curso, importe, referencia e ID del cobro cuando existe. `creado`, `preferencia` y `error_preferencia` no dan acceso. Una preferencia puede tener varios intentos: el primero usa la referencia original y los siguientes una referencia local con sufijo `-<pagoId>`. Cada cobro se concilia por separado.

Sólo `approved` sin devolución activa la inscripción. Una devolución total o parcial, un contracargo o la pérdida de la aprobación desactivan el acceso salvo que haya otro cobro aprobado del mismo curso. No se borra el progreso. La actualización del cobro, el registro y el acceso se guardan en una transacción. Los avisos repetidos o anteriores a `date_last_updated` no duplican inscripciones ni eventos; una aprobación atrasada no revierte un reembolso.

Una firma inválida recibe `401`. Un webhook válido sin compra coincidente se acusa con `200` sin otorgar acceso. Una falla de comunicación devuelve `502`; Mercado Pago puede reintentar. La verificación de una compra ajena o incompatible devuelve `404`. Consultá `error` en las respuestas de error y el panel de Webhooks para diagnosticar entregas.

## Pruebas

Ejecutá `dotnet test AilenMottaNails.Tests --filter FullyQualifiedName~PagosTests`. Las pruebas usan SQLite en memoria y respuestas HTTP controladas, sin credenciales ni cobros reales. No hay un modo de desbloqueo simulado en la aplicación.

En un ambiente de prueba aislado, comprá con una cuenta compradora distinta de la vendedora. Comprobá el retorno, la entrega del webhook aunque cierres la pestaña y una única inscripción activa. Reenviá el aviso desde el panel y verificá que no duplique eventos. Luego devolvé el pago de prueba y confirmá la baja del acceso. Un aviso del simulador sin una transacción real asociada no acredita un curso.

Referencias oficiales: [preferencias](https://www.mercadopago.com.ar/developers/es/reference/online-payments/checkout-pro/preferences/create-preference/post), [notificaciones](https://www.mercadopago.com.ar/developers/es/docs/checkout-pro/payment-notifications) y [consulta del pago](https://www.mercadopago.com.ar/developers/es/reference/payments/_payments_id/get).
