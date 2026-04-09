using System.Web.Mvc;
using Unity;
using Unity.Mvc5;

using Services.Interfaces;
using Services.Implementations;

namespace HomeNow
{
    public static class UnityConfig
    {
        public static void RegisterComponents()
        {
            var container = new UnityContainer();

            // ===== Register Services (ADD - không ?nh h??ng logic c?) =====
            container.RegisterType<Data.AppDbContext>();
            container.RegisterType<IPropertyService, PropertyService>();
            container.RegisterType<IVrService, VrService>();
            container.RegisterType<IAdminAuthService, AdminAuthService>();
          
            // N?u b?n có các service khác thì thêm t??ng t?:
            // container.RegisterType<ICityService, CityService>();
            // container.RegisterType<ILeadService, LeadService>();
            // container.RegisterType<IRedisCacheService, RedisCacheService>();

            DependencyResolver.SetResolver(new UnityDependencyResolver(container));
        }
    }
}