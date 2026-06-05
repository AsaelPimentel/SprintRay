using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using SprintRay.Models;

namespace SprintRay.Controllers
{
    public class AccessController : Controller
    {
        // GET: Access
        public ActionResult Index()
        {
            return View();
        }

        [HttpPost]
        public ActionResult Enter(String Username, string Password)
        {
            try
            {
                using (SprintRayEntities db = new SprintRayEntities())
                {
                    var lst = from d in db.Usuarios
                              where d.Usuario == Username && d.Password == Password select d;
                    if (lst.Count() > 0) { 
                        Usuarios oUser = lst.First();
                        Session["User"] = oUser;
                        return Content("1");
                    }
                    else
                    {
                        return Content("Usuario o contraseña no validos");
                    }
                }
                
            }
            catch (Exception ex) {
                return Content("Ocurrio un error vuelve a intentarlo mas tarde" + ex.Message);
            }
        }

        // =================================================================
        // MÉTODO PARA CERRAR SESIÓN
        // =================================================================
        [HttpGet]
        public ActionResult CerrarSesion()
        {
            // 1. Vaciamos la variable específica
            Session["User"] = null;

            // 2. Limpiamos y destruimos la sesión completa en el servidor
            Session.Clear();
            Session.Abandon();

            // 3. Redirigimos al Login
            return RedirectToAction("Index", "Access");
        }
    }
}