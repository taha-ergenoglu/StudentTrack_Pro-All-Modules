using Microsoft.EntityFrameworkCore;

namespace StudentTrackingPro.API.Models
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }
        public DbSet<Institution> Institutions { get; set; }
        public DbSet<Student> Students { get; set; }
        public DbSet<Exam> Exams { get; set; }
        public DbSet<Achievement> Achievements { get; set; }
        public DbSet<OMRForm> OMRForms { get; set; }
        public DbSet<Analysis> Analyses { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Institution>()
                .Property(i => i.MustChangePassword)
                .HasDefaultValue(true);
        }
    }
}
