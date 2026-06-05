using SprintRay.Filters;
using SprintRay.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace SprintRay.Controllers
{
    [VerifySession]
    public class ProductionController : Controller
    {
        private SprintRayEntities db = new SprintRayEntities();

        // GET: Production/Index (Dashboard de Producción)
        public ActionResult Index()
        {
            DateTime hoy = DateTime.Today;

            // 1. DEFINIMOS EL ÁREA DE PRODUCCIÓN
            int idAreaProd = 2;

            // =================================================================
            // PARTE A: CÁLCULO DE KPIs REALES (Tarjetas superiores)
            // =================================================================

            // Filtramos la producción de hoy SOLO para el Área 2
            var produccionHoy = db.Registro_Operacion_Diaria
                                  .Where(p => p.fecha == hoy && p.activo == true && p.id_area == idAreaProd)
                                  .ToList();

            int totalProducido = produccionHoy.Sum(p => (int?)p.cantidad_producida) ?? 0;
            int totalDefectos = produccionHoy.Sum(p => (int?)p.cantidad_defectuosa) ?? 0; // En producción será 0, pero lo calculamos para el Yield

            var metasHoy = db.Metas_Diarias.Where(m => m.fecha == hoy).ToList();
            int metaTotal = metasHoy.Sum(m => (int?)m.cantidad_meta) ?? 0;

            // Filtramos los tickets de riesgo SOLO para el área de Producción
            int ticketsRiesgo = db.RCCM_Tickets
                .Count(t => t.id_area == idAreaProd && t.estatus != "Cerrado" && t.fecha_limite_cuando <= hoy);

            // Enviamos los datos a la Vista
            ViewBag.TotalProducido = totalProducido;
            ViewBag.TotalDefectos = totalDefectos;
            ViewBag.MetaTotal = metaTotal;
            ViewBag.TicketsRiesgo = ticketsRiesgo;

            // Cálculo de Cumplimiento y Yield
            // 1. Calculamos el porcentaje matemático real
            double cumplimientoReal = metaTotal > 0 ? ((double)totalProducido / metaTotal) * 100 : 0;

            // 2. Lo topamos al 100% máximo usando Math.Min (Si es 105, se queda en 100. Si es 85, se queda en 85).
            ViewBag.Cumplimiento = Math.Min(cumplimientoReal, 100);
            ViewBag.Yield = totalProducido > 0 ? (double)(totalProducido - totalDefectos) / totalProducido * 100 : 0;


            // =================================================================
            // PARTE B: LÓGICA DEL CARRUSEL Y LA LETRA "P"
            // =================================================================
            int daysInMonth = DateTime.DaysInMonth(hoy.Year, hoy.Month);
            var productos = db.Productos.ToList();
            var carruselData = new List<SprintRay.Models.DashboardQualityViewModel>();

            DateTime primerDiaMes = new DateTime(hoy.Year, hoy.Month, 1);
            DateTime ultimoDiaMes = new DateTime(hoy.Year, hoy.Month, daysInMonth);

            var metasMes = db.Metas_Diarias.Where(m => m.fecha >= primerDiaMes && m.fecha <= ultimoDiaMes).ToList();

            // Filtramos la producción del mes SOLO para Producción (Área 2)
            var produccionMes = db.Registro_Operacion_Diaria
                                  .Where(p => p.fecha >= primerDiaMes && p.fecha <= ultimoDiaMes && p.activo == true && p.id_area == idAreaProd)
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
                                // Se pinta de verde si la producción alcanzó o superó la meta diaria
                                colorEstado = totalProducidoDia >= metaDelDia.cantidad_meta ? "verde" : "rojo";
                            }
                            else if (totalProducidoDia > 0)
                            {
                                // Si no había meta fijada, pero registraron producción, se pinta verde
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
        // CAPTURA DE PRODUCCIÓN (El equivalente a Quality/Create)
        // =================================================================

        [HttpGet]
        public ActionResult Create()
        {
            ViewBag.id_producto = new SelectList(db.Productos, "id_producto", "nombre");

            int idAreaProd = 2; // Producción
            DateTime hoy = DateTime.Today;
            DateTime primerDiaMes = new DateTime(hoy.Year, hoy.Month, 1);
            int diasEnMes = DateTime.DaysInMonth(hoy.Year, hoy.Month);
            DateTime ultimoDiaMes = new DateTime(hoy.Year, hoy.Month, diasEnMes);
            DateTime haceUnaSemana = hoy.AddDays(-7);

            // 1. Historial de la tabla inferior
            var historial = db.Registro_Operacion_Diaria
                              .Where(r => r.fecha >= haceUnaSemana && r.activo == true && r.id_area == idAreaProd)
                              .OrderByDescending(r => r.fecha)
                              .ToList();

            // 2. Datos para la Gráfica Semanal (Cumplimiento de Metas)
            var metasMes = db.Metas_Diarias.Where(m => m.fecha >= primerDiaMes && m.fecha <= ultimoDiaMes).ToList();
            var produccionMes = db.Registro_Operacion_Diaria
                                  .Where(p => p.fecha >= primerDiaMes && p.fecha <= ultimoDiaMes && p.activo == true && p.id_area == idAreaProd)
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

                // En Producción medimos % de Cumplimiento (Real / Meta)
                double porcentaje = metaDelDia > 0 ? Math.Round(((double)realDelDia / metaDelDia) * 100, 1) : 0;

                desgloseGeneral.Add(new DesgloseDiarioDTO
                {
                    DiaNombre = nombresDias[(int)fechaDia.DayOfWeek],
                    FechaCorta = fechaDia.ToString("dd/MM"),
                    Porcentaje = porcentaje > 120 ? 120 : porcentaje, // Topado visualmente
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

        // POST: Production/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(Registro_Operacion_Diaria model)
        {
            try
            {
                int idAreaProd = 2; // <-- 2 es Producción en tu BD

                if (ModelState.IsValid)
                {
                    // 1. PREVENCIÓN: Evitamos que se capturen dos registros del mismo producto el mismo día
                    var yaExiste = db.Registro_Operacion_Diaria.FirstOrDefault(r =>
                        r.fecha == model.fecha &&
                        r.id_producto == model.id_producto &&
                        r.id_area == idAreaProd &&
                        r.id_registro != model.id_registro &&
                        r.activo == true);

                    if (yaExiste != null)
                    {
                        TempData["Error"] = "Ya capturaste este producto hoy en Producción. Edita el registro en la tabla de abajo.";
                        return RedirectToAction("Create");
                    }

                    // =========================================================
                    // 2. NUEVA VALIDACIÓN: REVISAR LA META DIARIA
                    // =========================================================
                    var meta = db.Metas_Diarias.FirstOrDefault(m => m.fecha == model.fecha && m.id_producto == model.id_producto);

                    if (meta == null || meta.cantidad_meta <= 0)
                    {
                        TempData["Error"] = "Primero debes fijar una Meta Diaria para este producto en la fecha seleccionada.";
                        return RedirectToAction("Create");
                    }

                    if (model.cantidad_producida > meta.cantidad_meta)
                    {
                        TempData["Error"] = $"La cantidad a registrar ({model.cantidad_producida}) excede la meta diaria fijada ({meta.cantidad_meta} pz).";
                        return RedirectToAction("Create");
                    }
                    // =========================================================

                    // 3. GUARDAR O ACTUALIZAR
                    if (model.id_registro > 0)
                    {
                        var existente = db.Registro_Operacion_Diaria.Find(model.id_registro);
                        if (existente != null)
                        {
                            existente.fecha = model.fecha;
                            existente.id_producto = model.id_producto;
                            existente.cantidad_producida = model.cantidad_producida;
                            existente.id_area = idAreaProd; // Forzamos el área 2
                            TempData["Exito"] = "Registro de producción actualizado correctamente.";
                        }
                    }
                    else
                    {
                        model.activo = true;
                        model.id_area = idAreaProd; // Forzamos el área 2 al crear
                        model.cantidad_defectuosa = 0; // Producción no captura defectos
                        db.Registro_Operacion_Diaria.Add(model);
                        TempData["Exito"] = "Producción capturada correctamente.";
                    }

                    db.SaveChanges();
                    return RedirectToAction("Create");
                }
            }
            catch (Exception ex)
            {
                // Esto extraerá el error real de SQL si llega a fallar otra cosa
                string errorReal = ex.Message;
                if (ex.InnerException != null)
                {
                    errorReal += " | " + ex.InnerException.Message;
                    if (ex.InnerException.InnerException != null)
                        errorReal += " | " + ex.InnerException.InnerException.Message;
                }
                TempData["Error"] = "Error crítico al guardar: " + errorReal;
            }

            ViewBag.id_producto = new SelectList(db.Productos, "id_producto", "nombre", model.id_producto);
            return RedirectToAction("Create");
        }

        // POST: Eliminar lógico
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
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // --- NUEVO ENDPOINT API PARA RENDIMIENTO MENSUAL DE PRODUCCIÓN ---
        [HttpGet]
        public JsonResult GetCumplimientoMensualDetallado()
        {
            // Solo registros de Producción (id_area = 2)
            var queryProduccion = db.Registro_Operacion_Diaria.Where(p => p.activo == true && p.id_area == 2);
            var queryMetas = db.Metas_Diarias.AsQueryable();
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
                var registrosMes = queryProduccion.Where(p => p.fecha.Year == m.Year && p.fecha.Month == m.Month).ToList();
                var metasMes = queryMetas.Where(met => met.fecha.Year == m.Year && met.fecha.Month == m.Month).ToList();

                int producido = registrosMes.Sum(p => (int?)p.cantidad_producida) ?? 0;
                int meta = metasMes.Sum(met => (int?)met.cantidad_meta) ?? 0;

                // Producción mide cumplimiento
                double rendimiento = meta > 0 ? Math.Round(((double)producido / meta) * 100, 1) : 0;

                desgloseGeneral.Add(new { MesNombre = m.ToString("MMM yyyy"), Porcentaje = rendimiento });
            }

            // 2. Datos Filtrados por Producto
            var desglosePorProducto = new List<object>();
            foreach (var prod in productos)
            {
                var datosMeses = new List<double>();
                bool tieneDatos = false;

                foreach (var m in mesesList)
                {
                    var registrosMesProd = queryProduccion.Where(p => p.fecha.Year == m.Year && p.fecha.Month == m.Month && p.id_producto == prod.id_producto).ToList();
                    var metasMesProd = queryMetas.Where(met => met.fecha.Year == m.Year && met.fecha.Month == m.Month && met.id_producto == prod.id_producto).ToList();

                    int producido = registrosMesProd.Sum(p => (int?)p.cantidad_producida) ?? 0;
                    int meta = metasMesProd.Sum(met => (int?)met.cantidad_meta) ?? 0;

                    double rendimiento = meta > 0 ? Math.Round(((double)producido / meta) * 100, 1) : 0;

                    datosMeses.Add(rendimiento);
                    if (producido > 0 || meta > 0) tieneDatos = true;
                }

                if (tieneDatos)
                {
                    desglosePorProducto.Add(new { IdProducto = prod.id_producto, NombreProducto = prod.nombre, DatosMeses = datosMeses });
                }
            }

            return Json(new { General = desgloseGeneral, PorProducto = desglosePorProducto }, JsonRequestBehavior.AllowGet);
        }

        // =================================================================
        // METAS DIARIAS 
        // =================================================================
        public ActionResult MetasDiarias(DateTime? fechaInicio)
        {
            DateTime inicio;
            if (fechaInicio.HasValue) { inicio = fechaInicio.Value.Date; }
            else
            {
                DateTime hoy = DateTime.Today;
                int diasAlLunes = (int)hoy.DayOfWeek - (int)DayOfWeek.Monday;
                if (diasAlLunes < 0) { diasAlLunes += 7; }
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
                if (metaExistente != null) { metaExistente.cantidad_meta = cantidad; }
                else
                {
                    db.Metas_Diarias.Add(new Metas_Diarias { fecha = fecha, id_producto = id_producto, cantidad_meta = cantidad });
                }
                db.SaveChanges();
                return Json(new { success = true });
            }
            catch (Exception ex) { return Json(new { success = false, message = "Error: " + ex.Message }); }
        }

        // Vistas pendientes
        // GET: Production/Rendimiento
        public ActionResult Rendimiento()
        {
            return View();
        }

        [HttpGet]
        public JsonResult ObtenerDatosRendimiento(string filtro = "diario")
        {
            int idAreaProd = 2; // Producción
            DateTime hoy = DateTime.Today;
            DateTime fechaInicio;

            // 1. Determinar el rango hacia atrás según el filtro
            if (filtro == "diario") fechaInicio = hoy.AddDays(-14); // Últimos 15 días
            else if (filtro == "semanal") fechaInicio = hoy.AddDays(-56); // Últimas 8 semanas
            else fechaInicio = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(-5); // Últimos 6 meses

            var metasRaw = db.Metas_Diarias.Where(m => m.fecha >= fechaInicio).ToList();
            var prodRaw = db.Registro_Operacion_Diaria.Where(p => p.fecha >= fechaInicio && p.id_area == idAreaProd && p.activo == true).ToList();

            var labels = new List<string>();
            var metas = new List<int>();
            var produccion = new List<int>();
            var defectos = new List<int>();

            // 2. Agrupación matemática según el filtro
            if (filtro == "diario")
            {
                for (DateTime d = fechaInicio; d <= hoy; d = d.AddDays(1))
                {
                    labels.Add(d.ToString("dd MMM"));
                    metas.Add(metasRaw.Where(m => m.fecha == d).Sum(m => (int?)m.cantidad_meta) ?? 0);
                    produccion.Add(prodRaw.Where(p => p.fecha == d).Sum(p => (int?)p.cantidad_producida) ?? 0);
                    defectos.Add(prodRaw.Where(p => p.fecha == d).Sum(p => (int?)p.cantidad_defectuosa) ?? 0);
                }
            }
            else if (filtro == "semanal")
            {
                DateTime inicioSemana = fechaInicio;
                while (inicioSemana <= hoy)
                {
                    DateTime finSemana = inicioSemana.AddDays(6);
                    if (finSemana > hoy) finSemana = hoy;

                    labels.Add($"{inicioSemana:dd MMM} - {finSemana:dd MMM}");
                    metas.Add(metasRaw.Where(m => m.fecha >= inicioSemana && m.fecha <= finSemana).Sum(m => (int?)m.cantidad_meta) ?? 0);
                    produccion.Add(prodRaw.Where(p => p.fecha >= inicioSemana && p.fecha <= finSemana).Sum(p => (int?)p.cantidad_producida) ?? 0);
                    defectos.Add(prodRaw.Where(p => p.fecha >= inicioSemana && p.fecha <= finSemana).Sum(p => (int?)p.cantidad_defectuosa) ?? 0);

                    inicioSemana = inicioSemana.AddDays(7);
                }
            }
            else if (filtro == "mensual")
            {
                DateTime iter = fechaInicio;
                while (iter <= hoy)
                {
                    labels.Add(iter.ToString("MMM yyyy"));
                    metas.Add(metasRaw.Where(m => m.fecha.Month == iter.Month && m.fecha.Year == iter.Year).Sum(m => (int?)m.cantidad_meta) ?? 0);
                    produccion.Add(prodRaw.Where(p => p.fecha.Month == iter.Month && p.fecha.Year == iter.Year).Sum(p => (int?)p.cantidad_producida) ?? 0);
                    defectos.Add(prodRaw.Where(p => p.fecha.Month == iter.Month && p.fecha.Year == iter.Year).Sum(p => (int?)p.cantidad_defectuosa) ?? 0);

                    iter = iter.AddMonths(1);
                }
            }

            return Json(new { labels, metas, produccion, defectos }, JsonRequestBehavior.AllowGet);
        }
        // =================================================================
        // TABLERO RCCM (Gestión de Problemas - Área Producción)
        // =================================================================
        public ActionResult RCCM()
        {
            // Filtramos solo tickets del Área 2 (Producción)
            var tickets = db.RCCM_Tickets
                            .Include("Areas")
                            .Include("Productos")
                            .Include("Produccion_Issues_Tipos")
                            .Where(t => t.id_area == 2)
                            .ToList();

            ViewBag.id_area = new SelectList(db.Areas.Where(a => a.id_area == 2), "id_area", "nombre");
            ViewBag.id_producto = new SelectList(db.Productos, "id_producto", "nombre");
            ViewBag.id_issue_prod = new SelectList(db.Produccion_Issues_Tipos, "id_issue", "descripcion");

            return View(tickets);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult GuardarTicket(RCCM_Tickets ticket)
        {
            // Si estás en ProductionController, fuerza el área a 2 (Producción)
            // Si estás en QualityController, fuerza el área a 1 (Calidad)
            // Esto es más seguro que confiar en que el formulario siempre envíe el ID correcto

            if (ModelState.IsValid)
            {
                if (ticket.id_rccm > 0)
                {
                    var existente = db.RCCM_Tickets.Find(ticket.id_rccm);
                    if (existente != null)
                    {
                        existente.id_area = ticket.id_area;
                        existente.id_producto = ticket.id_producto;

                        // Asignamos según lo que llegue del formulario
                        existente.id_defecto = ticket.id_defecto;
                        existente.id_issue_prod = ticket.id_issue_prod;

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
            }

            // Si estás en ProductionController, redirige a "RCCM" de Production
            // Si estás en QualityController, redirige a "RCCM" de Quality
            return RedirectToAction("RCCM", "Production");
        }

        [HttpGet]
        public JsonResult ObtenerTicket(int id)
        {
            var t = db.RCCM_Tickets.Find(id);
            if (t == null) return Json(new { success = false }, JsonRequestBehavior.AllowGet);

            return Json(new
            {
                success = true,
                ticket = new
                {
                    id_rccm = t.id_rccm,
                    id_area = t.id_area,
                    id_producto = t.id_producto,
                    id_issue_prod = t.id_issue_prod,
                    problema_descripcion = t.problema_descripcion,
                    medida_contencion = t.medida_contencion,
                    plan_accion_como = t.plan_accion_como,
                    fecha_limite_cuando = t.fecha_limite_cuando.ToString("yyyy-MM-dd")
                }
            }, JsonRequestBehavior.AllowGet);
        }

        // 2. Mover estatus
        [HttpPost]
        public JsonResult ActualizarEstatus(int id, string nuevoEstatus)
        {
            var ticket = db.RCCM_Tickets.Find(id);
            if (ticket != null)
            {
                ticket.estatus = nuevoEstatus;
                db.SaveChanges();
                return Json(new { success = true });
            }
            return Json(new { success = false });
        }

        // 3. Eliminar
        [HttpPost]
        public JsonResult EliminarTicket(int id)
        {
            var ticket = db.RCCM_Tickets.Find(id);
            if (ticket != null)
            {
                db.RCCM_Tickets.Remove(ticket);
                db.SaveChanges();
                return Json(new { success = true });
            }
            return Json(new { success = false });
        }

        [HttpGet]
        [ActionName("ImprimirReporteRCCM")]
        public ActionResult ImprimirReporteRCCM(string tipoFiltro, string estatus, DateTime? fechaInicio, DateTime? fechaFin)
        {
            // 1. Filtramos desde el inicio por Área Producción (ID 2)
            var query = db.RCCM_Tickets
                          .Include("Areas")
                          .Include("Productos")
                          .Include("Produccion_Issues_Tipos")
                          .Where(t => t.id_area == 2)
                          .AsQueryable();

            DateTime hoy = DateTime.Today;

            // 2. Lógica de filtros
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

            // 3. Preparación de datos para la vista
            ViewBag.FiltroAplicado = tipoFiltro;
            ViewBag.EstatusFiltrado = estatus;
            ViewBag.RangoTexto = (fechaInicio.HasValue && fechaFin.HasValue)
                ? $"del {fechaInicio.Value:dd/MM/yyyy} al {fechaFin.Value:dd/MM/yyyy}"
                : $"al {hoy:dd/MM/yyyy}";

            ViewBag.EsProduccion = true;

            // ¡AQUÍ ESTÁ LA CORRECCIÓN! Apuntando a su propia carpeta de Producción
            return View("~/Views/Production/ReporteImpresion.cshtml", listaReportes);
        }

        [HttpGet]
        public ActionResult ImprimirTicketIndividual(int id)
        {
            // Buscamos el ticket en la tabla unificada RCCM_Tickets
            var ticket = db.RCCM_Tickets
                           .Include("Areas")
                           .Include("Productos")
                           .Include("Produccion_Issues_Tipos")
                           .FirstOrDefault(t => t.id_rccm == id);

            if (ticket == null)
            {
                return HttpNotFound("El ticket no existe.");
            }

            ViewBag.EsProduccion = true;
            ViewBag.FiltroAplicado = "Ticket";
            ViewBag.RangoTexto = $"Ticket #{ticket.id_rccm}";

            // ¡AQUÍ ESTÁ LA CORRECCIÓN! Apuntando a su propia carpeta de Producción
            return View("~/Views/Production/ReporteImpresion.cshtml", new List<RCCM_Tickets> { ticket });
        }

        // =================================================================
        // CATÁLOGO DE ISSUES (Producción)
        // =================================================================

        // GET: Production/CatalogoIssues
        public ActionResult CatalogoIssues()
        {
            var lista = db.Produccion_Issues_Tipos.OrderByDescending(i => i.id_issue).ToList();
            return View(lista);
        }

        // POST: Crear Issue vía AJAX
        [HttpPost]
        public JsonResult CrearIssueAjax(string descripcion)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(descripcion))
                    return Json(new { success = false, message = "La descripción es obligatoria" });

                var nuevo = new Produccion_Issues_Tipos
                {
                    descripcion = descripcion
                };
                db.Produccion_Issues_Tipos.Add(nuevo);
                db.SaveChanges();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // POST: Eliminar Issue vía AJAX
        [HttpPost]
        public JsonResult EliminarIssueAjax(int id)
        {
            var i = db.Produccion_Issues_Tipos.Find(id);
            if (i != null)
            {
                db.Produccion_Issues_Tipos.Remove(i);
                db.SaveChanges();
                return Json(new { success = true });
            }
            return Json(new { success = false });
        }

        // =================================================================
        // CLASES DE APOYO (DTOs para Gráficas de Producción)
        // =================================================================
        public class DesgloseDiarioDTO
        {
            public string DiaNombre { get; set; }
            public string FechaCorta { get; set; }
            public double Porcentaje { get; set; }
            public double PorcentajeReal { get; set; }
            public bool EsHoy { get; set; }
            public string SemanaNombre { get; set; }
        }

        public class DesgloseProductoDTO
        {
            public int IdProducto { get; set; }
            public string NombreProducto { get; set; }
            public List<double> DatosDias { get; set; }
        }
    }


}