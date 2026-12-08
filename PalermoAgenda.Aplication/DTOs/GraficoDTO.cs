namespace PalermoAgenda.Application.DTOs
{
    // Datos de un gráfico: una etiqueta por barra y una o varias series de valores
    // (varias series = barras apiladas, por ejemplo un color por servicio)
    public record GraficoDTO
    {
        public List<string> Etiquetas { get; set; } = new();
        public List<SerieGraficoDTO> Series { get; set; } = new();
        // Opcional: un color por etiqueta (por ejemplo, el color de cada estado de cita)
        public List<string> Colores { get; set; } = new();
    }

    public record SerieGraficoDTO
    {
        public string Nombre { get; set; } = null!;
        public List<decimal> Valores { get; set; } = new();
    }
}
