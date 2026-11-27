using DrivingLessons.Models;
using Microsoft.EntityFrameworkCore;

namespace DrivingLessons.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<DrivingSchool> Schools => Set<DrivingSchool>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuizAttempt> Attempts => Set<QuizAttempt>();
    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<DrivingSchool>().Property(s => s.QuestionsPerTest).HasDefaultValue(10);
        b.Entity<DrivingSchool>().Property(s => s.SecondsPerQuestion).HasDefaultValue(1);
        b.Entity<DrivingSchool>().Property(s => s.PassMarkPercent).HasDefaultValue(80);

        b.Entity<AppUser>().HasIndex(u => u.Username).IsUnique();

        b.Entity<AppUser>().HasOne(u => u.School).WithMany(s => s.Users)
            .HasForeignKey(u => u.SchoolId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<Question>().HasOne<DrivingSchool>().WithMany()
            .HasForeignKey(q => q.SchoolId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<QuizAttempt>().HasOne(a => a.Learner).WithMany(u => u.Attempts)
            .HasForeignKey(a => a.LearnerId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<QuizAttempt>().HasMany(a => a.Answers).WithOne(x => x.Attempt)
            .HasForeignKey(x => x.AttemptId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<AttemptAnswer>().HasOne(x => x.Question).WithMany()
            .HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
    }
}
