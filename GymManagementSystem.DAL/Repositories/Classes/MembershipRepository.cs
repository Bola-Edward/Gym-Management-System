using GymManagementSystem.DAL.Models;
using GymManagementSystem.DAL.Repositories.Interfaces;
using GymManagementSystem.Data.Contexts;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;

namespace GymManagementSystem.DAL.Repositories.Classes
{
    public class MembershipRepository : Repository<MemberShip>, IMembershipRepository
    {
        private readonly GymDbContext _dbContext;

        public MembershipRepository(GymDbContext dbContext) : base(dbContext)
        {
            _dbContext = dbContext;
        }



        public async Task<List<MemberShip>> GetAllMembershipsWithMemberAndPlanAsync(Expression<Func<MemberShip, bool>>? predicate = null,
           CancellationToken cancellationToken = default)
        {
            IQueryable<MemberShip> query = _dbContext.Memberships.AsNoTracking().Include(m => m.Plan).Include(m => m.Member);

            if (predicate is not null) query = query.Where(predicate);

            return await query.ToListAsync(cancellationToken);
        }

        public Task<List<Member>> GetAvailableMembersForSessionAsync(int sessionId, CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;
            return _dbContext.Memberships
                .AsNoTracking()
                .Where(m => m.EndDate > now
                    && !_dbContext.Bookings.Any(b => b.SessionId == sessionId && b.MemberId == m.MemberId))
                .Include(m => m.Member)
                .Select(m => m.Member!)
                .Distinct()
                .ToListAsync(cancellationToken);
        }
    }
}
