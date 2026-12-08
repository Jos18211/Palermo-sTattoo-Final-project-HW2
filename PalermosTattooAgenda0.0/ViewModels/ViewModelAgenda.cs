using Microsoft.AspNetCore.Mvc.Rendering;
using PalermoAgenda.Application.DTOs;

namespace PalermosTattooAgenda0.Web.ViewModels
{
    // Datos de una semana de la agenda de un artista
    public class ViewModelAgenda
    {
        public int IdArtista { get; set; }
        public string NombreArtista { get; set; } = "";
        public DateOnly Lunes { get; set; }
        public SelectList? Artistas { get; set; }
        public List<HorarioDTO> Horarios { get; set; } = new();
        public List<BloqueoDTO> Bloqueos { get; set; } = new();
        public List<CitaDTO> Citas { get; set; } = new();
        public ICollection<EstadoCitaDTO> Estados { get; set; } = new List<EstadoCitaDTO>();
        public int HoraDesde { get; set; } = 8;
        public int HoraHasta { get; set; } = 20;
    }
}
