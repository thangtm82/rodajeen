# AiEditor

AiEditor convierte instrucciones en ajustes de un clip de video. Funciona con Ollama en el mismo equipo. Instala Ollama, descarga el modelo con `ollama pull qwen2.5:3b` y deja el servicio activo en `127.0.0.1:11434`. La descarga inicial requiere internet. Rodaje envía al servicio el texto de la petición y las instrucciones de formato, sin archivos, rutas ni fotogramas.

1. Pausa la reproducción y selecciona un clip de video en una pista desbloqueada. Coloca el cursor dentro del clip.
2. Abre **Herramientas → AiEditor** y escribe, por ejemplo, «Pon la escala al 125 %, gira 15 grados y deja la opacidad al 80 %».
3. Pulsa **Proponer cambios**. Revisa los valores absolutos. El modelo puede interpretar mal una orden u omitir una parte. Si la propuesta no coincide, edita el texto y vuelve a generarla.
4. **Aplicar** crea un único paso en el historial. **Cerrar** descarta la propuesta. Usa **Ctrl+Z** para deshacer.

La escala admite del 1 al 400 %, la rotación de −360 a 360 grados y la opacidad del 0 al 100 %. Si una propiedad ya está animada, se crea o actualiza un fotograma clave en el cursor. Las demás propiedades modificadas se aplican a todo el clip.

Esta versión no analiza imágenes, genera material, corta clips ni modifica el audio.
