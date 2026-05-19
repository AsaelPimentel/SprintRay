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

            // Si el usuario no está autenticado, redirigirlo al login
            if (oUser == null)
            {
                if (!(filterContext.Controller is AccessController))
                {
                    filterContext.HttpContext.Response.Redirect("~/Access/Index");
                    return;
                }
            }
            else
            {
                // Si ya está autenticado y quiere entrar a AccessController, redirigirlo al Home
                if (filterContext.Controller is AccessController)
                {
                    filterContext.HttpContext.Response.Redirect("~/Home/Index");
                    return;
                }
            }

            base.OnActionExecuting(filterContext);
        }
    }
}