using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using SprintRay.Models;

namespace SprintRay.Controllers
{
    public class QualityController : Controller
    {
        private SprintRayEntities db = new SprintRayEntities();

        // =================================================================
        // 1. DASHBOARD PRINCIPAL (+QDIP -> Quality)
        // =================================================================
        public ActionResult Index()
        {
            DateTime hoy = DateTime.Today;

            // ESTA ES LA VARIABLE QUE FALTABA (Debe estar dentro del método)
            int idAreaCalidad = 1;

            // -----------------------------------------------------------------
            // PARTE A: TU LÓGICA ORIGINAL
            // -----------------------------------------------------------------
            var produccionHoy = db.Registro_Operacion_Diaria
                                  .Where(p => p.fecha == hoy && p.activo == true && p.id_area == idAreaCalidad)
                                  .ToList();

            int totalProducido = produccionHoy.Sum(p => (int?)p.cantidad_producida) ?? 0;
            int totalDefectos = produccionHoy.Sum(p => (int?)p.cantidad_defectuosa) ?? 0;

            var metasHoy = db.Metas_Diarias.Where(m => m.fecha == hoy).ToList();
            int metaTotal = metasHoy.Sum(m => (int?)m.cantidad_meta) ?? 0;

            int ticketsRiesgo = db.RCCM_Tickets
                .Count(t => t.estatus != "Cerrado" && t.fecha_limite_cuando <= hoy);

            ViewBag.TotalProducido = totalProducido;
            ViewBag.TotalDefectos = totalDefectos;
            ViewBag.MetaTotal = metaTotal;
            ViewBag.TicketsRiesgo = ticketsRiesgo;

            ViewBag.Cumplimiento = metaTotal > 0 ? (double)totalProducido / metaTotal * 100 : 0;
            ViewBag.Yield = totalProducido > 0 ? (double)(totalProducido - totalDefectos) / totalProducido * 100 : 0;


            // -----------------------------------------------------------------
            // PARTE B: NUEVA LÓGICA PARA LA LETRA "Q" Y EL CARRUSEL
            // -----------------------------------------------------------------
            int daysInMonth = DateTime.DaysInMonth(hoy.Year, hoy.Month);
            var productos = db.Productos.ToList();
            var carruselData = new List<SprintRay.Models.DashboardQualityViewModel>();

            DateTime primerDiaMes = new DateTime(hoy.Year, hoy.Month, 1);
            DateTime ultimoDiaMes = new DateTime(hoy.Year, hoy.Month, daysInMonth);

            var metasMes = db.Metas_Diarias.Where(m => m.fecha >= primerDiaMes && m.fecha <= ultimoDiaMes).ToList();

            var produccionMes = db.Registro_Operacion_Diaria
                                  .Where(p => p.fecha >= primerDiaMes && p.fecha <= ultimoDiaMes && p.activo == true && p.id_area == idAreaCalidad)
                                  .ToList();

            foreach (var prod in productos)
            {
                var diasHabiles = new List<SprintRay.Models.DiaMetaViewModel>();
                int contadorDiasHabiles = 1;

                for (int i = 1; i <= daysInMonth; i++)
                {
                    DateTime fechaIteracion = new DateTime(hoy.Year, hoy.Month, i);

                    if (fechaIteracion.DayOfWeek != DayOfWeek.Saturday && fechaIteracion.DayOfWeek != DayOfWeek.Sunday)
                    {
                        string colorEstado = "gris";

                        if (fechaIteracion <= hoy)
                        {
                            var metaDelDia = metasMes.FirstOrDefault(m => m.id_producto == prod.id_producto && m.fecha == fechaIteracion);
                            var produccionDelDia = produccionMes.Where(p => p.id_producto == prod.id_producto && p.fecha == fechaIteracion).ToList();

                            int totalProducidoDia = produccionDelDia.Sum(p => (int?)p.cantidad_producida) ?? 0;

                            if (metaDelDia != null && metaDelDia.cantidad_meta > 0)
                            {
                                colorEstado = totalProducidoDia >= metaDelDia.cantidad_meta ? "verde" : "rojo";
                            }
                            else if (totalProducidoDia > 0)
                            {
                                colorEstado = "verde";
                            }
                        }

                        diasHabiles.Add(new SprintRay.Models.DiaMetaViewModel
                        {
                            Dia = contadorDiasHabiles,
                            Fecha = fechaIteracion,
                            EstadoColor = colorEstado
                        });

                        contadorDiasHabiles++;
                    }
                }

                carruselData.Add(new SprintRay.Models.DashboardQualityViewModel
                {
                    NombreProducto = prod.nombre,
                    DiasHabiles = diasHabiles
                });
            }

            return View(carruselData);
        }

        // =================================================================
        // 2. METAS DIARIAS (Planeación)
        // =================================================================
        public ActionResult MetasDiarias(DateTime? fechaInicio)
        {
            DateTime inicio;

            if (fechaInicio.HasValue)
            {
                inicio = fechaInicio.Value.Date; // Limpia cualquier hora residual
            }
            else
            {
                DateTime hoy = DateTime.Today; // Usa Today para fijar la hora a las 00:00:00
                int diasAlLunes = (int)hoy.DayOfWeek - (int)DayOfWeek.Monday;
                if (diasAlLunes < 0)
                {
                    diasAlLunes += 7; // Ajuste preventivo por si es Domingo (0)
                }
                inicio = hoy.AddDays(-diasAlLunes);
            }

            DateTime finDeSemana = inicio.AddDays(6);

            var productos = db.Productos.ToList();
            var metas = db.Metas_Diarias.Where(m => m.fecha >= inicio && m.fecha <= finDeSemana).ToList();

            ViewBag.FechaInicio = inicio;
            ViewBag.Productos = productos;
            return View(metas);
        }


        // =================================================================
        // 3. CAPTURA DE PRODUCCIÓN (Operación)
        // =================================================================

        // --- MÉTODO GET ---
        public ActionResult Create()
        {
            ViewBag.id_producto = new SelectList(db.Productos, "id_producto", "nombre");

            int idAreaCalidad = 1; // <-- 1 es Calidad en tu BD

            DateTime hoy = DateTime.Today;
            DateTime primerDiaMes = new DateTime(hoy.Year, hoy.Month, 1);
            int diasEnMes = DateTime.DaysInMonth(hoy.Year, hoy.Month);
            DateTime ultimoDiaMes = new DateTime(hoy.Year, hoy.Month, diasEnMes);
            DateTime haceUnaSemana = hoy.AddDays(-7);

            // 1. Filtrar historial SOLO para Calidad (Área 1)
            var historial = db.Registro_Operacion_Diaria
                              .Where(p => p.fecha >= haceUnaSemana && p.activo == true && p.id_area == idAreaCalidad)
                              .OrderByDescending(p => p.fecha)
                              .ToList();

            var metasMes = db.Metas_Diarias.Where(m => m.fecha >= primerDiaMes && m.fecha <= ultimoDiaMes).ToList();

            // 2. Filtrar producción del mes SOLO para Calidad (Para que las gráficas funcionen bien)
            var produccionMes = db.Registro_Operacion_Diaria
                                  .Where(p => p.fecha >= primerDiaMes && p.fecha <= ultimoDiaMes && p.activo == true && p.id_area == idAreaCalidad)
                                  .ToList();

            var productos = db.Productos.ToList();

            string[] nombresDias = { "Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado" };
            var desgloseGeneral = new List<DesgloseDiarioDTO>();
            int offsetSemana = (int)primerDiaMes.DayOfWeek;

            for (int i = 1; i <= diasEnMes; i++)
            {
                DateTime fechaDia = new DateTime(hoy.Year, hoy.Month, i);
                int numeroSemana = (i + offsetSemana - 1) / 7 + 1;

                int metaDelDia = metasMes.Where(m => m.fecha.Date == fechaDia.Date).Sum(m => (int?)m.cantidad_meta) ?? 0;
                int realDelDia = produccionMes.Where(p => p.fecha.Date == fechaDia.Date).Sum(p => (int?)p.cantidad_producida) ?? 0;

                double porcentaje = metaDelDia > 0 ? Math.Round(((double)realDelDia / metaDelDia) * 100, 1) : 0;

                desgloseGeneral.Add(new DesgloseDiarioDTO
                {
                    DiaNombre = nombresDias[(int)fechaDia.DayOfWeek],
                    FechaCorta = fechaDia.ToString("dd/MM"),
                    Porcentaje = porcentaje > 120 ? 120 : porcentaje,
                    PorcentajeReal = porcentaje,
                    EsHoy = fechaDia.Date == hoy.Date,
                    SemanaNombre = $"Week {numeroSemana}"
                });
            }

            var desglosePorProducto = new List<DesgloseProductoDTO>();
            foreach (var prod in productos)
            {
                if (metasMes.Any(m => m.id_producto == prod.id_producto))
                {
                    var datosDias = new List<double>();
                    for (int i = 1; i <= diasEnMes; i++)
                    {
                        DateTime fechaDia = new DateTime(hoy.Year, hoy.Month, i);
                        int metaProd = metasMes.Where(m => m.fecha.Date == fechaDia.Date && m.id_producto == prod.id_producto).Sum(m => (int?)m.cantidad_meta) ?? 0;
                        int realProd = produccionMes.Where(p => p.fecha.Date == fechaDia.Date && p.id_producto == prod.id_producto).Sum(p => (int?)p.cantidad_producida) ?? 0;

                        double porcentaje = metaProd > 0 ? Math.Round(((double)realProd / metaProd) * 100, 1) : 0;
                        datosDias.Add(porcentaje > 120 ? 120 : porcentaje);
                    }

                    desglosePorProducto.Add(new DesgloseProductoDTO
                    {
                        IdProducto = prod.id_producto,
                        NombreProducto = prod.nombre,
                        DatosDias = datosDias
                    });
                }
            }

            ViewBag.DesgloseSemanal = desgloseGeneral;
            ViewBag.DesglosePorProducto = desglosePorProducto;
            ViewBag.RangoSemana = $"Mes de {hoy:MMMM yyyy}";

            return View(historial);
        }

        // --- MÉTODO POST (Guarda o Edita) ---
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(Registro_Operacion_Diaria model)
        {
            try
            {
                int idAreaCalidad = 1; // <-- 1 es Calidad en tu BD

                if (ModelState.IsValid)
                {
                    var meta = db.Metas_Diarias.FirstOrDefault(m => m.fecha == model.fecha && m.id_producto == model.id_producto);
                    if (meta == null || meta.cantidad_meta <= 0)
                    {
                        TempData["Error"] = "Primero debes fijar una Meta Diaria para este producto en la fecha seleccionada.";
                        return RedirectToAction("Create");
                    }

                    // Calculamos lo que Calidad ya ha capturado para que no se pase de la meta
                    int produccionPrevia = db.Registro_Operacion_Diaria
                        .Where(p => p.fecha == model.fecha && p.id_producto == model.id_producto && p.id_registro != model.id_registro && p.activo == true && p.id_area == idAreaCalidad)
                        .Sum(p => (int?)p.cantidad_producida) ?? 0;

                    if ((produccionPrevia + model.cantidad_producida) > meta.cantidad_meta)
                    {
                        TempData["Error"] = $"Excede la meta diaria ({meta.cantidad_meta}). Ya capturado en Calidad: {produccionPrevia}.";
                        return RedirectToAction("Create");
                    }

                    if (model.id_registro > 0)
                    {
                        var existente = db.Registro_Operacion_Diaria.Find(model.id_registro);
                        if (existente != null)
                        {
                            existente.fecha = model.fecha;
                            existente.id_producto = model.id_producto;
                            existente.cantidad_producida = model.cantidad_producida;
                            existente.cantidad_defectuosa = model.cantidad_defectuosa;
                            existente.id_area = idAreaCalidad; // Forzamos el área 1
                            TempData["Exito"] = "Registro actualizado correctamente.";
                        }
                    }
                    else
                    {
                        model.activo = true;
                        model.id_area = idAreaCalidad; // Forzamos el área 1 al crear
                        db.Registro_Operacion_Diaria.Add(model);
                        TempData["Exito"] = "Registro de calidad guardado correctamente.";
                    }
                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                string errorReal = ex.Message;
                if (ex.InnerException != null)
                {
                    errorReal += " | " + ex.InnerException.Message;
                    if (ex.InnerException.InnerException != null)
                        errorReal += " | " + ex.InnerException.InnerException.Message;
                }
                TempData["Error"] = "Error al guardar: " + errorReal;
            }
            return RedirectToAction("Create");
        }

        // --- BORRADO LÓGICO ---
        [HttpPost]
        public JsonResult EliminarProduccionLogico(int id)
        {
            try
            {
                var registro = db.Registro_Operacion_Diaria.Find(id);
                if (registro != null)
                {
                    registro.activo = false;
                    db.SaveChanges();
                    return Json(new { success = true });
                }
                return Json(new { success = false, message = "No se encontró el registro." });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        // --- ENDPOINT API PARA RENDIMIENTO MENSUAL ---
        [HttpGet]
        public JsonResult GetRendimientoMensualDetallado()
        {
            var query = db.Registro_Operacion_Diaria.Where(p => p.activo == true);
            var productos = db.Productos.ToList();

            var hoy = DateTime.Today;
            var mesesList = new List<DateTime>();
            for (int i = 5; i >= 0; i--)
            {
                mesesList.Add(hoy.AddMonths(-i));
            }

            // 1. Datos Globales por Mes
            var desgloseGeneral = new List<object>();
            foreach (var m in mesesList)
            {
                var registrosMes = query.Where(p => p.fecha.Year == m.Year && p.fecha.Month == m.Month).ToList();
                int producido = registrosMes.Sum(p => p.cantidad_producida);
                int defectuoso = registrosMes.Sum(p => p.cantidad_defectuosa);
                double rendimiento = producido > 0 ? Math.Round(((double)(producido - defectuoso) / producido) * 100, 1) : 0;

                desgloseGeneral.Add(new
                {
                    MesNombre = m.ToString("MMM yyyy"),
                    Porcentaje = rendimiento
                });
            }

            // 2. Datos Filtrados por Producto
            var desglosePorProducto = new List<object>();
            foreach (var prod in productos)
            {
                var datosMeses = new List<double>();
                bool tieneDatos = false;

                foreach (var m in mesesList)
                {
                    var registrosMesProd = query.Where(p => p.fecha.Year == m.Year && p.fecha.Month == m.Month && p.id_producto == prod.id_producto).ToList();
                    int producido = registrosMesProd.Sum(p => p.cantidad_producida);
                    int defectuoso = registrosMesProd.Sum(p => p.cantidad_defectuosa);
                    double rendimiento = producido > 0 ? Math.Round(((double)(producido - defectuoso) / producido) * 100, 1) : 0;

                    datosMeses.Add(rendimiento);
                    if (producido > 0) tieneDatos = true;
                }

                if (tieneDatos)
                {
                    desglosePorProducto.Add(new
                    {
                        IdProducto = prod.id_producto,
                        NombreProducto = prod.nombre,
                        DatosMeses = datosMeses
                    });
                }
            }

            return Json(new { General = desgloseGeneral, PorProducto = desglosePorProducto }, JsonRequestBehavior.AllowGet);
        }

        // =================================================================
        // CLASES DE APOYO (DTOs)
        // =================================================================
        public class DesgloseDiarioDTO
        {
            public string DiaNombre { get; set; }
            public string FechaCorta { get; set; }
            public double Porcentaje { get; set; }
            public double PorcentajeReal { get; set; }
            public bool EsHoy { get; set; }

            public string SemanaNombre { get; set; } // <--- NUEVA PROPIEDAD
        }

        public class DesgloseProductoDTO
        {
            public int IdProducto { get; set; }
            public string NombreProducto { get; set; }
            public List<double> DatosDias { get; set; } // Contiene los 7 porcentajes de la semana
        }

        // =================================================================
        // 4. TABLERO RCCM (Gestión de Problemas - CALIDAD)
        // =================================================================
        public ActionResult RCCM()
        {
            // 1. FILTRAMOS SOLO TICKETS DE CALIDAD (Área 1)
            var tickets = db.RCCM_Tickets
                            .Include("Areas")
                            .Include("Productos")
                            .Include("Defectos_Tipos")
                            .Where(t => t.id_area == 1) // <-- FILTRO APLICADO
                            .ToList();

            // 2. Filtramos el catálogo para que solo envíe el Área 1
            ViewBag.id_area = new SelectList(db.Areas.Where(a => a.id_area == 1), "id_area", "nombre");
            ViewBag.id_producto = new SelectList(db.Productos, "id_producto", "nombre");
            ViewBag.id_defecto = new SelectList(db.Defectos_Tipos, "id_defecto", "descripcion");

            return View(tickets);
        }

        [HttpGet]
        public JsonResult ObtenerTicket(int id)
        {
            try
            {
                var t = db.RCCM_Tickets.Find(id);
                if (t != null)
                {
                    return Json(new
                    {
                        success = true,
                        ticket = new
                        {
                            id_rccm = t.id_rccm,
                            id_area = t.id_area,
                            id_producto = t.id_producto,
                            id_defecto = t.id_defecto,
                            problema_descripcion = t.problema_descripcion ?? "",
                            medida_contencion = t.medida_contencion ?? "",
                            plan_accion_como = t.plan_accion_como ?? "",
                            fecha_limite_cuando = t.fecha_limite_cuando.ToString("yyyy-MM-dd")
                        }
                    }, JsonRequestBehavior.AllowGet);
                }
                return Json(new { success = false, message = "Ticket no encontrado." }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public ActionResult GuardarTicket(RCCM_Tickets ticket)
        {
            if (ModelState.IsValid)
            {
                // BLINDAJE: Forzamos el Área 1 (Calidad) pase lo que pase en el HTML
                ticket.id_area = 1;

                if (ticket.id_rccm > 0)
                {
                    var existente = db.RCCM_Tickets.Find(ticket.id_rccm);
                    if (existente != null)
                    {
                        existente.id_area = 1; // Mantenemos el Área 1
                        existente.id_producto = ticket.id_producto;
                        existente.id_defecto = ticket.id_defecto;
                        existente.problema_descripcion = ticket.problema_descripcion;
                        existente.medida_contencion = ticket.medida_contencion;
                        existente.plan_accion_como = ticket.plan_accion_como;
                        existente.fecha_limite_cuando = ticket.fecha_limite_cuando;
                    }
                }
                else
                {
                    ticket.fecha_reporte = DateTime.Now;
                    ticket.estatus = "Abierto";
                    db.RCCM_Tickets.Add(ticket);
                }

                db.SaveChanges();
                return RedirectToAction("RCCM");
            }

            ViewBag.id_area = new SelectList(db.Areas.Where(a => a.id_area == 1), "id_area", "nombre", ticket.id_area);
            ViewBag.id_producto = new SelectList(db.Productos, "id_producto", "nombre", ticket.id_producto);
            ViewBag.id_defecto = new SelectList(db.Defectos_Tipos, "id_defecto", "descripcion", ticket.id_defecto);

            return View("RCCM", db.RCCM_Tickets.Include("Areas").Include("Productos").Where(t => t.id_area == 1).ToList());
        }

        // ---> AQUÍ ESTÁN LAS DOS FUNCIONES QUE FALTABAN, YA BLINDADAS <---

        [HttpPost]
        public JsonResult ActualizarEstatus(int id, string nuevoEstatus)
        {
            try
            {
                var ticket = db.RCCM_Tickets.Find(id);
                if (ticket != null)
                {
                    ticket.estatus = nuevoEstatus;
                    db.SaveChanges();
                    return Json(new { success = true });
                }
                return Json(new { success = false, message = "El ticket no se encontró en la base de datos." });
            }
            catch (System.Data.Entity.Validation.DbEntityValidationException dbEx)
            {
                string errores = "";
                foreach (var validationErrors in dbEx.EntityValidationErrors)
                {
                    foreach (var validationError in validationErrors.ValidationErrors)
                    {
                        errores += validationError.PropertyName + ": " + validationError.ErrorMessage + "\n";
                    }
                }
                return Json(new { success = false, message = "Error de validación en BD:\n" + errores });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error interno: " + ex.Message });
            }
        }

        [HttpPost]
        public JsonResult EliminarTicket(int id)
        {
            try
            {
                var ticket = db.RCCM_Tickets.Find(id);
                if (ticket != null)
                {
                    db.RCCM_Tickets.Remove(ticket);
                    db.SaveChanges();
                    return Json(new { success = true });
                }
                return Json(new { success = false, message = "El ticket no existe." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "No se puede eliminar. Error: " + ex.Message });
            }
        }

        // --- MÉTODO ACCESORIO: IMPRESIÓN DE REPORTES FILTRADOS ---
        [HttpGet]
        public ActionResult ImprimirReporteRCCM(string tipoFiltro, string estatus, DateTime? fechaInicio, DateTime? fechaFin)
        {
            // FILTRAMOS DESDE EL INICIO POR ÁREA 1 (Calidad)
            var query = db.RCCM_Tickets.Include("Areas").Include("Productos").Include("Defectos_Tipos").Where(t => t.id_area == 1).AsQueryable();
            DateTime hoy = DateTime.Today;

            switch (tipoFiltro)
            {
                case "rangoFechas":
                    if (fechaInicio.HasValue && fechaFin.HasValue)
                        query = query.Where(t => t.fecha_reporte >= fechaInicio.Value && t.fecha_reporte <= fechaFin.Value);
                    break;
                case "porEstatus":
                    if (!string.IsNullOrEmpty(estatus))
                        query = query.Where(t => t.estatus == estatus);
                    break;
                case "estatusRango":
                    if (!string.IsNullOrEmpty(estatus) && fechaInicio.HasValue && fechaFin.HasValue)
                        query = query.Where(t => t.estatus == estatus && t.fecha_reporte >= fechaInicio.Value && t.fecha_reporte <= fechaFin.Value);
                    break;
                case "todoElMes":
                    DateTime inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
                    query = query.Where(t => t.fecha_reporte >= inicioMes && t.fecha_reporte <= hoy);
                    break;
                case "todoElMesEstatus":
                    DateTime inicioMesEst = new DateTime(hoy.Year, hoy.Month, 1);
                    if (!string.IsNullOrEmpty(estatus))
                        query = query.Where(t => t.estatus == estatus && t.fecha_reporte >= inicioMesEst && t.fecha_reporte <= hoy);
                    break;
            }

            var listaReportes = query.OrderByDescending(t => t.fecha_reporte).ToList();

            ViewBag.FiltroAplicado = tipoFiltro;
            ViewBag.EstatusFiltrado = estatus;
            ViewBag.RangoTexto = (fechaInicio.HasValue && fechaFin.HasValue)
                ? $"del {fechaInicio.Value:dd/MM/yyyy} al {fechaFin.Value:dd/MM/yyyy}"
                : $"al {hoy:dd/MM/yyyy}";

            return View("ReporteImpresion", listaReportes);
        }

        // =================================================================
        // MÉTODO EXCLUSIVO PARA IMPRIMIR UN TICKET INDIVIDUAL
        // =================================================================
        [HttpGet]
        public ActionResult ImprimirTicketIndividual(int id)
        {
            // Buscamos solo si es de Calidad
            var ticket = db.RCCM_Tickets
                           .Include("Areas")
                           .Include("Productos")
                           .Include("Defectos_Tipos")
                           .FirstOrDefault(t => t.id_rccm == id && t.id_area == 1);

            if (ticket == null)
            {
                return HttpNotFound("El ticket de incidencia no existe o no pertenece a Calidad.");
            }

            var listaUnica = new List<RCCM_Tickets> { ticket };

            ViewBag.FiltroAplicado = "Individual";
            ViewBag.EstatusFiltrado = ticket.estatus;
            ViewBag.RangoTexto = $"Ticket #{ticket.id_rccm}";

            return View("ReporteImpresion", listaUnica);
        }

        // =================================================================
        // 5. CATÁLOGO DE DEFECTOS (Configuración)
        // =================================================================

        // GET: Quality/CatalogoDefectos
        public ActionResult CatalogoDefectos()
        {
            var lista = db.Defectos_Tipos.OrderByDescending(d => d.id_defecto).ToList();
            return View(lista);
        }

        // POST: Crear Defecto vía AJAX
        [HttpPost]
        public JsonResult CrearDefectoAjax(string descripcion, DateTime fecha)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(descripcion))
                    return Json(new { success = false, message = "La descripción es obligatoria" });

                var nuevo = new Defectos_Tipos
                {
                    descripcion = descripcion,
                    fecha_hallazgo = fecha
                };
                db.Defectos_Tipos.Add(nuevo);
                db.SaveChanges();

                return Json(new { success = true, id = nuevo.id_defecto });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // POST: Eliminar Defecto vía AJAX
        [HttpPost]
        public JsonResult EliminarDefectoAjax(int id)
        {
            var d = db.Defectos_Tipos.Find(id);
            if (d != null)
            {
                db.Defectos_Tipos.Remove(d);
                db.SaveChanges();
                return Json(new { success = true });
            }
            return Json(new { success = false });
        }


        // =================================================================
        // 6. APARTADO DE RENDIMIENTO (Gráficas Analíticas)
        // =================================================================

        // GET: Quality/Rendimiento
        public ActionResult Rendimiento()
        {
            return View();
        }

        // GET: Quality/GetRendimientoData
        [HttpGet]
        public JsonResult GetRendimientoData(string filtro = "diario")
        {
            int idAreaCalidad = 1; // <-- ¡CRÍTICO! Filtrar solo Calidad
            DateTime hoy = DateTime.Today;
            DateTime fechaInicio;

            // 1. Calculamos la fecha de corte directo para la base de datos (Optimización de Memoria)
            if (filtro == "diario") fechaInicio = hoy.AddDays(-14); // Últimos 15 días
            else if (filtro == "semanal") fechaInicio = hoy.AddDays(-70); // Últimas 10 semanas
            else fechaInicio = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(-11); // Últimos 12 meses

            // 2. Traemos solo los registros necesarios y del Área 1
            var queryRaw = db.Registro_Operacion_Diaria
                             .Where(p => p.activo == true && p.id_area == idAreaCalidad && p.fecha >= fechaInicio)
                             .ToList();

            object datosProcesados;

            switch (filtro?.ToLower())
            {
                case "semanal":
                    datosProcesados = queryRaw
                        .GroupBy(p => new
                        {
                            Año = p.fecha.Year,
                            Semana = System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(p.fecha, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Monday)
                        })
                        .OrderBy(g => g.Key.Año).ThenBy(g => g.Key.Semana) // Orden de antiguo a nuevo para la gráfica
                        .Select(g => new
                        {
                            Etiqueta = $"Sem {g.Key.Semana} - {g.Key.Año}",
                            Producido = g.Sum(x => x.cantidad_producida),
                            Defectuoso = g.Sum(x => x.cantidad_defectuosa),
                            Rendimiento = g.Sum(x => x.cantidad_producida) > 0
                                ? Math.Round(((double)(g.Sum(x => x.cantidad_producida) - g.Sum(x => x.cantidad_defectuosa)) / g.Sum(x => x.cantidad_producida)) * 100, 1)
                                : 0
                        }).ToList();
                    break;

                case "mensual":
                    datosProcesados = queryRaw
                        .GroupBy(p => new { Año = p.fecha.Year, Mes = p.fecha.Month })
                        .OrderBy(g => g.Key.Año).ThenBy(g => g.Key.Mes)
                        .Select(g => new
                        {
                            Etiqueta = new DateTime(g.Key.Año, g.Key.Mes, 1).ToString("MMM yyyy"),
                            Producido = g.Sum(x => x.cantidad_producida),
                            Defectuoso = g.Sum(x => x.cantidad_defectuosa),
                            Rendimiento = g.Sum(x => x.cantidad_producida) > 0
                                ? Math.Round(((double)(g.Sum(x => x.cantidad_producida) - g.Sum(x => x.cantidad_defectuosa)) / g.Sum(x => x.cantidad_producida)) * 100, 1)
                                : 0
                        }).ToList();
                    break;

                case "diario":
                default:
                    datosProcesados = queryRaw
                        .GroupBy(p => p.fecha)
                        .OrderBy(g => g.Key)
                        .Select(g => new
                        {
                            Etiqueta = g.Key.ToString("dd MMM"),
                            Producido = g.Sum(x => x.cantidad_producida),
                            Defectuoso = g.Sum(x => x.cantidad_defectuosa),
                            Rendimiento = g.Sum(x => x.cantidad_producida) > 0
                                ? Math.Round(((double)(g.Sum(x => x.cantidad_producida) - g.Sum(x => x.cantidad_defectuosa)) / g.Sum(x => x.cantidad_producida)) * 100, 1)
                                : 0
                        }).ToList();
                    break;
            }

            return Json(datosProcesados, JsonRequestBehavior.AllowGet);
        }

    }
}