using Core.Models;
using System.Data.Entity;

namespace Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext() : base("HomeNowConnection")
        {
            // Tắt lazy loading để tránh query N+1 trong production
            this.Configuration.LazyLoadingEnabled = false;

            // Tắt proxy để serialize JSON nhanh hơn
            this.Configuration.ProxyCreationEnabled = false;
        }

        // =========================
        // PROPERTY SYSTEM
        // =========================

        public DbSet<Property> Properties { get; set; }
        public DbSet<PropertyTranslation> PropertyTranslations { get; set; }
        public DbSet<PropertyImage> PropertyImages { get; set; }
        public DbSet<PropertyType> PropertyTypes { get; set; }

        public DbSet<City> Cities { get; set; }

     
        public DbSet<Ward> Wards { get; set; }

        public DbSet<PriceFilter> PriceFilters { get; set; }
        public DbSet<AmenityMaster> AmenitiesMaster { get; set; }
        // =========================
        // VR SYSTEM
        // =========================

        public DbSet<VrScene> VrScenes { get; set; }
        public DbSet<VrSceneTranslation> VrSceneTranslations { get; set; }

        public DbSet<VrHotspot> VrHotspots { get; set; }
        public DbSet<VrHotspotTranslation> VrHotspotTranslations { get; set; }

        // =========================
        // USERS
        // =========================

        public DbSet<User> Users { get; set; }

        // =========================
        // LEADS / CONTACT
        // =========================

        public DbSet<Lead> Leads { get; set; }
        public DbSet<ViewingRequest> ViewingRequests { get; set; }

        // =========================
        // FAVORITES
        // =========================

        public DbSet<Favorite> Favorites { get; set; }

        // =========================
        // EF CONFIG
        // =========================

        //protected override void OnModelCreating(DbModelBuilder modelBuilder)
        //{
        //    modelBuilder.HasDefaultSchema("public");

        //    modelBuilder.Entity<PropertyTranslation>()
        //        .HasIndex(p => new { p.PropertyId, p.LangCode })
        //        .IsUnique();

        //    modelBuilder.Entity<VrSceneTranslation>()
        //        .HasIndex(p => new { p.SceneId, p.LangCode })
        //        .IsUnique();

        //    base.OnModelCreating(modelBuilder);
        //}
        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema("public");

            modelBuilder.Entity<PropertyTranslation>()
                .HasIndex(p => new { p.PropertyId, p.LangCode })
                .IsUnique();

            modelBuilder.Entity<VrSceneTranslation>()
                .HasIndex(p => new { p.SceneId, p.LangCode })
                .IsUnique();

            modelBuilder.Entity<PropertyImage>()
                .HasIndex(p => p.PropertyId);

            modelBuilder.Entity<PropertyImage>()
                .HasIndex(p => new { p.PropertyId, p.SortOrder });

            base.OnModelCreating(modelBuilder);
        }
    }
}






           
       

      
        

  


