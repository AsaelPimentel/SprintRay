using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace SprintRay.Models
{
    public class DashboardQualityViewModel
    {
        public string NombreProducto { get; set; }
        public List<DiaMetaViewModel> DiasHabiles { get; set; }
    }

    public class DiaMetaViewModel
    {
        public int Dia { get; set; }
        public DateTime Fecha { get; set; }
        public string EstadoColor { get; set; } // "verde", "rojo", "gris"
    }
}