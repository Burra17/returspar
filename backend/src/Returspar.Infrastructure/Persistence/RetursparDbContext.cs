using Microsoft.EntityFrameworkCore;

namespace Returspar.Infrastructure.Persistence;

// Tabellerna läggs till här när storyerna behöver dem (order, lager, bedömning).
public class RetursparDbContext(DbContextOptions<RetursparDbContext> options) : DbContext(options);
