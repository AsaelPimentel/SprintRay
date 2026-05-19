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

            var produccionHoy = db.Produccion_Calidad.Where(p => p.fecha == hoy).ToList();
            int totalProducido = produccionHoy.Sum(p => p.cantidad_producida);
            int totalDefectos = produccionHoy.Sum(p => p.cantidad_defectuosa);

            var metasHoy = db.Metas_Diarias.Where(m => m.fecha == hoy).ToList();
            int metaTotal = metasHoy.Sum(m => m.cantidad_meta);

            int ticketsRiesgo = db.RCCM_Tickets
                .Count(t => t.estatus != "Cerrado" && t.fecha_limite_cuando <= hoy);

            ViewBag.TotalProducido = totalProducido;
            ViewBag.TotalDefectos = totalDefectos;
            ViewBag.MetaTotal = metaTotal;
            ViewBag.TicketsRiesgo = ticketsRiesgo;

            ViewBag.Cumplimiento = metaTotal > 0 ? (double)totalProducido / metaTotal * 100 : 0;
            ViewBag.Yield = totalProducido > 0 ? (double)(totalProducido - totalDefectos) / totalProducido * 100 : 0;

            return View();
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

        [HttpPost]
        public JsonResult GuardarMeta(DateTime fecha, int id_producto, int cantidad)
        {
            try
            {
                var metaExistente = db.Metas_Diarias.FirstOrDefault(m => m.fecha == fecha && m.id_producto == id_producto);
                if (metaExistente != null)
                {
                    metaExistente.cantidad_meta = cantidad;
                }
                else
                {
                    Metas_Diarias nuevaMeta = new Metas_Diarias
                    {
                        fecha = fecha,
                        id_producto = id_producto,
                        cantidad_meta = cantidad
                    };
                    db.Metas_Diarias.Add(nuevaMeta);
                }
                db.SaveChanges();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // =================================================================
        // 3. CAPTURA DE PRODUCCIÓN (Operación)
        // =================================================================

        // --- MÉTODO GET ---
        public ActionResult Create()
        {
            ViewBag.id_producto = new SelectList(db.Productos, "id_producto", "nombre");

            DateTime hoy = DateTime.Today;
            DateTime inicioSemana = hoy.AddDays(-(int)hoy.DayOfWeek + (int)DayOfWeek.Monday);
            DateTime finSemana = inicioSemana.AddDays(6);
            DateTime haceUnaSemana = hoy.AddDays(-7);

            var historial = db.Produccion_Calidad
                              .Where(p => p.fecha >= haceUnaSemana && p.activo == true)
                              .OrderByDescending(p => p.fecha)
                              .ToList();

            var metasSemana = db.Metas_Diarias.Where(m => m.fecha >= inicioSemana && m.fecha <= finSemana).ToList();
            var produccionSemana = db.Produccion_Calidad.Where(p => p.fecha >= inicioSemana && p.fecha <= finSemana && p.activo == true).ToList();
            var productos = db.Productos.ToList();

            string[] nombresDias = { "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo" };

            var desgloseGeneral = new List<DesgloseDiarioDTO>();
            for (int i = 0; i < 7; i++)
            {
                DateTime fechaDia = inicioSemana.AddDays(i);
                int metaDelDia = metasSemana.Where(m => m.fecha.Date == fechaDia.Date).Sum(m => (int?)m.cantidad_meta) ?? 0;
                int realDelDia = produccionSemana.Where(p => p.fecha.Date == fechaDia.Date).Sum(p => (int?)p.cantidad_producida) ?? 0;

                double porcentaje = metaDelDia > 0 ? Math.Round(((double)realDelDia / metaDelDia) * 100, 1) : 0;

                desgloseGeneral.Add(new DesgloseDiarioDTO
                {
                    DiaNombre = nombresDias[i],
                    FechaCorta = fechaDia.ToString("dd/MM"),
                    Porcentaje = porcentaje > 120 ? 120 : porcentaje,
                    PorcentajeReal = porcentaje,
                    EsHoy = fechaDia.Date == hoy.Date
                });
            }

            var desglosePorProducto = new List<DesgloseProductoDTO>();
            foreach (var prod in productos)
            {
                if (metasSemana.Any(m => m.id_producto == prod.id_producto))
                {
                    var datosDias = new List<double>();
                    for (int i = 0; i < 7; i++)
                    {
                        DateTime fechaDia = inicioSemana.AddDays(i);
                        int metaProd = metasSemana.Where(m => m.fecha.Date == fechaDia.Date && m.id_producto == prod.id_producto).Sum(m => (int?)m.cantidad_meta) ?? 0;
                        int realProd = produccionSemana.Where(p => p.fecha.Date == fechaDia.Date && p.id_producto == prod.id_producto).Sum(p => (int?)p.cantidad_producida) ?? 0;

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
            ViewBag.RangoSemana = $"Semana del {inicioSemana:dd/MM} al {finSemana:dd/MM}";

            return View(historial);
        }

        // --- MÉTODO POST (Guarda o Edita) ---
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(Produccion_Calidad model)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    var meta = db.Metas_Diarias.FirstOrDefault(m => m.fecha == model.fecha && m.id_producto == model.id_producto);
                    if (meta == null || meta.cantidad_meta <= 0)
                    {
                        TempData["Error"] = "Primero debes fijar una Meta Diaria para este producto en la fecha seleccionada.";
                        return RedirectToAction("Create");
                    }

                    int produccionPrevia = db.Produccion_Calidad
                        .Where(p => p.fecha == model.fecha && p.id_producto == model.id_producto && p.id_registro != model.id_registro && p.activo == true)
                        .Sum(p => (int?)p.cantidad_producida) ?? 0;

                    if ((produccionPrevia + model.cantidad_producida) > meta.cantidad_meta)
                    {
                        TempData["Error"] = $"Excede la meta diaria ({meta.cantidad_meta}). Ya capturado: {produccionPrevia}.";
                        return RedirectToAction("Create");
                    }

                    if (model.id_registro > 0)
                    {
                        var existente = db.Produccion_Calidad.Find(model.id_registro);
                        if (existente != null)
                        {
                            existente.fecha = model.fecha;
                            existente.id_producto = model.id_producto;
                            existente.cantidad_producida = model.cantidad_producida;
                            existente.cantidad_defectuosa = model.cantidad_defectuosa;
                            TempData["Exito"] = "Registro actualizado correctamente.";
                        }
                    }
                    else
                    {
                        model.activo = true;
                        db.Produccion_Calidad.Add(model);
                        TempData["Exito"] = "Registro de producción guardado correctamente.";
                    }
                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Ocurrió un error: " + ex.Message;
            }
            return RedirectToAction("Create");
        }

        // --- BORRADO LÓGICO ---
        [HttpPost]
        public JsonResult EliminarProduccionLogico(int id)
        {
            try
            {
                var registro = db.Produccion_Calidad.Find(id);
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
            var query = db.Produccion_Calidad.Where(p => p.activo == true);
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
        }

        public class DesgloseProductoDTO
        {
            public int IdProducto { get; set; }
            public string NombreProducto { get; set; }
            public List<double> DatosDias { get; set; } // Contiene los 7 porcentajes de la semana
        }

        // =================================================================
        // 4. TABLERO RCCM (Gestión de Problemas)
        // =================================================================
        public ActionResult RCCM()
        {
            var tickets = db.RCCM_Tickets.Include("Areas").Include("Productos").Include("Defectos_Tipos").ToList();

            ViewBag.id_area = new SelectList(db.Areas, "id_area", "nombre");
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
                if (ticket.id_rccm > 0)
                {
                    var existente = db.RCCM_Tickets.Find(ticket.id_rccm);
                    if (existente != null)
                    {
                        existente.id_area = ticket.id_area;
                        existente.id_producto = ticket.id_producto;
                        existente.id_defecto = ticket.id_defecto;
                        existente.problema_descripcion = ticket.problema_descripcion;
                        existente.medida_contencion = ticket.medida_contencion;
                        existente.plan_accion_como = ticket.plan_accion_como; // <-- CORREGIDO COMPLETAMENTE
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

            ViewBag.id_area = new SelectList(db.Areas, "id_area", "nombre", ticket.id_area);
            ViewBag.id_producto = new SelectList(db.Productos, "id_producto", "nombre", ticket.id_producto);
            ViewBag.id_defecto = new SelectList(db.Defectos_Tipos, "id_defecto", "descripcion", ticket.id_defecto);

            return View("RCCM", db.RCCM_Tickets.Include("Areas").Include("Productos").ToList());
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
            var query = db.RCCM_Tickets.Include("Areas").Include("Productos").AsQueryable();
            DateTime hoy = DateTime.Today;

            switch (tipoFiltro)
            {
                case "rangoFechas":
                    if (fechaInicio.HasValue && fechaFin.HasValue)
                    {
                        query = query.Where(t => t.fecha_reporte >= fechaInicio.Value && t.fecha_reporte <= fechaFin.Value);
                    }
                    break;

                case "porEstatus":
                    if (!string.IsNullOrEmpty(estatus))
                    {
                        query = query.Where(t => t.estatus == estatus);
                    }
                    break;

                case "estatusRango":
                    if (!string.IsNullOrEmpty(estatus) && fechaInicio.HasValue && fechaFin.HasValue)
                    {
                        query = query.Where(t => t.estatus == estatus && t.fecha_reporte >= fechaInicio.Value && t.fecha_reporte <= fechaFin.Value);
                    }
                    break;

                case "todoElMes":
                    DateTime inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
                    query = query.Where(t => t.fecha_reporte >= inicioMes && t.fecha_reporte <= hoy);
                    break;

                case "todoElMesEstatus":
                    DateTime inicioMesEst = new DateTime(hoy.Year, hoy.Month, 1);
                    if (!string.IsNullOrEmpty(estatus))
                    {
                        query = query.Where(t => t.estatus == estatus && t.fecha_reporte >= inicioMesEst && t.fecha_reporte <= hoy);
                    }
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
        // MÉTODO EXCLUSIVO PARA IMPRIMIR UN TICKET INDIVIDUAL (Evita Error 404)
        // =================================================================
        [HttpGet]
        public ActionResult ImprimirTicketIndividual(int id)
        {
            var ticket = db.RCCM_Tickets
                           .Include("Areas")
                           .Include("Productos")
                           .Include("Defectos_Tipos")
                           .FirstOrDefault(t => t.id_rccm == id);

            if (ticket == null)
            {
                return HttpNotFound("El ticket de incidencia no existe.");
            }

            // Metemos el ticket único en una lista para poder reutilizar tu vista actual
            var listaUnica = new List<RCCM_Tickets> { ticket };

            ViewBag.FiltroAplicado = "Individual";
            ViewBag.EstatusFiltrado = ticket.estatus;
            ViewBag.RangoTexto = $"Ticket #{ticket.id_rccm}";

            // Mandamos llamar a la misma vista de reportes que ya tienes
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
        public JsonResult GetRendimientoData(string filtro)
        {
            // 1. Filtrar únicamente los registros activos
            var query = db.Produccion_Calidad.Where(p => p.activo == true).ToList(); // <--- TRUCO: Traemos a memoria primero

            object datosProcesados;

            switch (filtro?.ToLower())
            {
                case "semanal":
                    datosProcesados = query
                        .GroupBy(p => new
                        {
                            Año = p.fecha.Year,
                            // Calculamos la semana del año de forma estándar en C#
                            Semana = System.Globalization.CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(p.fecha, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Monday)
                        })
                        .OrderByDescending(g => g.Key.Año).ThenByDescending(g => g.Key.Semana)
                        .Take(10) // Últimas 10 semanas
                        .Select(g => new
                        {
                            Etiqueta = $"Sem {g.Key.Semana} - {g.Key.Año}",
                            Producido = g.Sum(x => x.cantidad_producida),
                            Defectuoso = g.Sum(x => x.cantidad_defectuosa),
                            Rendimiento = g.Sum(x => x.cantidad_producida) > 0
                                ? Math.Round(((double)(g.Sum(x => x.cantidad_producida) - g.Sum(x => x.cantidad_defectuosa)) / g.Sum(x => x.cantidad_producida)) * 100, 1)
                                : 0
                        })
                        .OrderBy(x => x.Etiqueta)
                        .ToList();
                    break;

                case "mensual":
                    datosProcesados = query
                        .GroupBy(p => new
                        {
                            Año = p.fecha.Year,
                            Mes = p.fecha.Month
                        })
                        .OrderByDescending(g => g.Key.Año).ThenByDescending(g => g.Key.Mes)
                        .Take(12) // Mostrar los últimos 12 meses
                        .Select(g => new
                        {
                            Etiqueta = new DateTime(g.Key.Año, g.Key.Mes, 1).ToString("MMM yyyy"),
                            Producido = g.Sum(x => x.cantidad_producida),
                            Defectuoso = g.Sum(x => x.cantidad_defectuosa),
                            Rendimiento = g.Sum(x => x.cantidad_producida) > 0
                                ? Math.Round(((double)(g.Sum(x => x.cantidad_producida) - g.Sum(x => x.cantidad_defectuosa)) / g.Sum(x => x.cantidad_producida)) * 100, 1)
                                : 0
                        })
                        .OrderBy(x => x.Etiqueta)
                        .ToList();
                    break;

                case "diario":
                default:
                    datosProcesados = query
                        .GroupBy(p => p.fecha)
                        .OrderByDescending(g => g.Key)
                        .Take(15) // Últimos 15 días laborados
                        .Select(g => new
                        {
                            Etiqueta = g.Key.ToString("dd MMM"),
                            Producido = g.Sum(x => x.cantidad_producida),
                            Defectuoso = g.Sum(x => x.cantidad_defectuosa),
                            Rendimiento = g.Sum(x => x.cantidad_producida) > 0
                                ? Math.Round(((double)(g.Sum(x => x.cantidad_producida) - g.Sum(x => x.cantidad_defectuosa)) / g.Sum(x => x.cantidad_producida)) * 100, 1)
                                : 0
                        })
                        .OrderBy(x => x.Etiqueta)
                        .ToList();
                    break;
            }

            return Json(datosProcesados, JsonRequestBehavior.AllowGet);
        }   

    }
}