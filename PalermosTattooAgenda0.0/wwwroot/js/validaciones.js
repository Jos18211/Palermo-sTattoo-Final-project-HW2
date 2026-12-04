// Validaciones del lado del cliente (se carga después de jquery.validate y jquery.validate.unobtrusive)
(function ($) {
    if (!$ || !$.validator) return;

    // Mensajes predeterminados de jQuery Validation en el idioma activo
    // (vienen de TextosValidacion.resx por medio de _ValidationScriptsPartial;
    // solo se usan cuando el campo no trae su propio mensaje desde el servidor)
    $.each(window.textosValidacion || {}, function (regla, texto) {
        // Los textos con {0} llevan parámetros (largo máximo, rango...)
        $.validator.messages[regla] = texto.includes("{0}") ? $.validator.format(texto) : texto;
    });

    // [CustomDateValidation]: la fecha no puede ser anterior a hoy
    // "hoy" viene del servidor en formato yyyy-MM-dd (data-val-fechaminima-hoy)
    $.validator.addMethod("fechaminima", function (value, element, hoy) {
        if (this.optional(element)) return true;
        // Las fechas yyyy-MM-dd se pueden comparar como texto
        return value >= hoy;
    });

    $.validator.unobtrusive.adapters.add("fechaminima", ["hoy"], function (options) {
        options.rules["fechaminima"] = options.params.hoy;
        options.messages["fechaminima"] = options.message;
    });
})(window.jQuery);
