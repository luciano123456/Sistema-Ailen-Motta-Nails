using AilenMottaNails.DAL;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AilenMottaNails.Application.Configuration;

// EF generates the SQL Server deployment script offline, without production credentials.
public class DesignContext : IDesignTimeDbContextFactory<AcademiaDb>
{
    public AcademiaDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AcademiaDb>().UseSqlServer().Options);
}
