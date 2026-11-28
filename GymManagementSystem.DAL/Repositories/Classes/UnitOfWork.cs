using GymManagementSystem.DAL.Models;
using GymManagementSystem.DAL.Repositories.Interfaces;
using GymManagementSystem.Data.Contexts;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Data;
using System.Text;

namespace GymManagementSystem.DAL.Repositories.Classes
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly GymDbContext _dbContext;


        public IMemberRepository Members { get; }
        public ITrainerRepository Trainers { get; }
        public IPlanRepository Plans { get; }
        public ISessionRepository Sessions { get; }
        public IBookingRepository Bookings { get; }
        public IMembershipRepository Memberships { get; }



        public IRepository<Category> Categories { get; }
        public IRepository<HealthRecord> HealthRecords { get; }


        public UnitOfWork(GymDbContext context)
        {
            _dbContext = context ?? throw new ArgumentNullException(nameof(context));


            Members = new MemberRepository(_dbContext);
            Trainers = new TrainerRepository(_dbContext);
            Plans = new PlanRepository(_dbContext);
            Sessions = new SessionRepository(_dbContext);


            Bookings = new BookingRepository(_dbContext);
            Memberships = new MembershipRepository(_dbContext);
            Categories = new Repository<Category>(_dbContext);
            HealthRecords = new Repository<HealthRecord>(_dbContext);
        }


        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            return await _dbContext.SaveChangesAsync(cancellationToken);
        }


        public async Task ExecuteInTransactionAsync(Func<Task> action, IsolationLevel isolationLevel = IsolationLevel.RepeatableRead, CancellationToken cancellationToken = default)
        {
            var strategy = _dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _dbContext.Database.BeginTransactionAsync(isolationLevel, cancellationToken);
                try
                {
                    await action();
                    await tx.CommitAsync(cancellationToken);
                }
                catch
                {
                    await tx.RollbackAsync(cancellationToken);
                    throw;
                }
            });
        }


        public async ValueTask DisposeAsync()
        {
            if (_dbContext != null)
            {
                await _dbContext.DisposeAsync();
            }

            GC.SuppressFinalize(this);
        }
    }
}
