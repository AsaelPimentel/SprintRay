using SprintRay.Controllers;
using SprintRay.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace SprintRay.Filters
{
    public class VerifySession : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            var oUser = (Usuarios)HttpContext.Current.Session["User"];

            if (oUser == null)
            {
                if (!(filterContext.Controller is AccessController))
                {
                    filterContext.Result = new RedirectResult("~/Access/Index");
                    return;
                }
            }
            else
            {
                // Si ya está autenticado y quiere entrar a AccessController...
                if (filterContext.Controller is AccessController)
                {
                    // EXCEPCIÓN: Si la acción que está solicitando es "CerrarSesion", ¡déjalo pasar!
                    string accion = filterContext.ActionDescriptor.ActionName;
                    if (accion != "CerrarSesion")
                    {
                        filterContext.Result = new RedirectResult("~/Home/Index");
                        return;
                    }
                }
            }

            base.OnActionExecuting(filterContext);
        }
    }
}