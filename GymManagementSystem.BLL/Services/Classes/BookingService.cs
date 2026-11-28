using AutoMapper;
using GymManagementSystem.BLL.Common;
using GymManagementSystem.BLL.Services.Interfaces;
using GymManagementSystem.BLL.ViewModels.BookingViewModels;
using GymManagementSystem.BLL.ViewModels.MembershipViewModels;
using GymManagementSystem.BLL.ViewModels.SessionViewModels;
using GymManagementSystem.DAL.Models;
using GymManagementSystem.DAL.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GymManagementSystem.BLL.Services.Classes
{
    public class BookingService : IBookingService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public BookingService(IUnitOfWork unitOfWork, IMapper mapper)
        {
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result> CancelBookingAsync(int memberId, int sessionId, CancellationToken cancellationToken = default)
        {
            var session = await _unitOfWork.Sessions.GetByIdAsync(sessionId, cancellationToken);
            if (session is null) return Result.NotFound("Session not found.");

            if (session.StartDate <= DateTime.Now)
                return Result.Fail("Cannot cancel a booking for a session that has already started.");

            var booking = await _unitOfWork.Bookings.FindAsync(b => b.SessionId == sessionId && b.MemberId == memberId, cancellationToken, trackChanges: true);
            if (booking is null) return Result.NotFound("Booking not found.");

            await _unitOfWork.Bookings.SoftDeleteAsync(booking, cancellationToken);

            var result = await _unitOfWork.SaveChangesAsync(cancellationToken);
            return result > 0 ? Result.Ok() : Result.Fail("Booking Cancel Failed");
        }

        public async Task<Result> MarkAttendedAsync(int memberId, int sessionId, CancellationToken cancellationToken = default)
        {
            var booking = await _unitOfWork.Bookings.FindAsync(b => b.MemberId == memberId && b.SessionId == sessionId, cancellationToken, trackChanges: true);
            if (booking is null) return Result.NotFound("Booking not found.");

            booking.IsAttended = true;
            booking.UpdatedAt = DateTime.UtcNow;  // M5: audit timestamp -> UTC
            _unitOfWork.Bookings.Update(booking);

            var result = await _unitOfWork.SaveChangesAsync(cancellationToken);
            return result > 0 ? Result.Ok() : Result.Fail("Failed to Mark As Attended");
        }

        public async Task<Result> CreateNewBookingAsync(CreateBookingViewModel model, CancellationToken cancellationToken = default)
        {
            Result operationResult = Result.Ok();

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                // Load session WITHOUT track-lock first (for initial guard checks)
                var session = await _unitOfWork.Sessions.GetByIdAsync(model.SessionId, cancellationToken);
                if (session is null) { operationResult = Result.NotFound("Session not found."); return; }

                if (session.StartDate <= DateTime.Now)
                { operationResult = Result.Fail("Cannot book a session that has already started."); return; }

                // Acquire row-level update lock BEFORE counting to prevent race condition (H2)
                await _unitOfWork.Sessions.LockSessionRowAsync(model.SessionId, cancellationToken);

                var hasActiveMembership = await _unitOfWork.Memberships.AnyAsync(
                    m => m.MemberId == model.MemberId && m.EndDate > DateTime.UtcNow, cancellationToken);  // M5: UTC
                if (!hasActiveMembership)
                { operationResult = Result.Fail("Member does not have an active membership."); return; }

                var alreadyBooked = await _unitOfWork.Bookings
                    .AnyAsync(b => b.SessionId == model.SessionId && b.MemberId == model.MemberId, cancellationToken);
                if (alreadyBooked)
                { operationResult = Result.Fail("Member is already booked for this session."); return; }

                var booked = await _unitOfWork.Sessions.GetCountOfBookedSlotsAsync(model.SessionId, cancellationToken);
                if (booked >= session.Capacity)
                { operationResult = Result.Fail("Session is full."); return; }

                var bookingEntity = _mapper.Map<Booking>(model);
                await _unitOfWork.Bookings.AddAsync(bookingEntity, cancellationToken);

                var result = await _unitOfWork.SaveChangesAsync(cancellationToken);
                if (result <= 0) operationResult = Result.Fail("Failed To Book Session");
            }, cancellationToken: cancellationToken);

            return operationResult;
        }

        public async Task<Result<IEnumerable<SessionViewModel>>> GetAllSessionsAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                var sessions = await _unitOfWork.Sessions.GetAllSessionsWithTrainerAndCategoryAsync(
                    x => x.EndDate >= DateTime.Now, cancellationToken);

                if (!sessions.Any())
                    return Result<IEnumerable<SessionViewModel>>.Ok(Enumerable.Empty<SessionViewModel>());  // M6: was null!

                var viewModels = _mapper.Map<IEnumerable<SessionViewModel>>(sessions).ToList();

                var sessionIds = viewModels.Select(v => v.Id);
                var countMap = await _unitOfWork.Sessions.GetBookedCountsBySessionIdsAsync(sessionIds, cancellationToken);  // H1: single batched query

                foreach (var vm in viewModels)
                    vm.BookedCount = countMap.TryGetValue(vm.Id, out var count) ? count : 0;  // M9: actual booked count

                return Result<IEnumerable<SessionViewModel>>.Ok(viewModels);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return Result<IEnumerable<SessionViewModel>>.Fail("An unexpected error occurred while loading sessions.");
            }
        }

        public Task<Result<IEnumerable<MemberForSessionViewModel>>> GetMembersForUpcomingBySessionIdAsync(int sessionId, CancellationToken cancellationToken = default)
            => GetMembersBySessionIdAsync(sessionId, cancellationToken);

        public Task<Result<IEnumerable<MemberForSessionViewModel>>> GetMembersForOngoingBySessionIdAsync(int sessionId, CancellationToken cancellationToken = default)
            => GetMembersBySessionIdAsync(sessionId, cancellationToken);

        private async Task<Result<IEnumerable<MemberForSessionViewModel>>> GetMembersBySessionIdAsync(int sessionId, CancellationToken cancellationToken)
        {
            try
            {
                var bookings = await _unitOfWork.Bookings.GetBySessionIdAsync(sessionId, cancellationToken);
                return Result<IEnumerable<MemberForSessionViewModel>>.Ok(_mapper.Map<IEnumerable<MemberForSessionViewModel>>(bookings));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return Result<IEnumerable<MemberForSessionViewModel>>.Fail("An unexpected error occurred while loading session members.");
            }
        }

        public async Task<IEnumerable<MemberSelectListViewModel>> GetMembersForDropDownAsync(int sessionId, CancellationToken cancellationToken = default)
        {
            // H6: pushed filtering to SQL — no memory loads of full tables
            var members = await _unitOfWork.Memberships.GetAvailableMembersForSessionAsync(sessionId, cancellationToken);
            return _mapper.Map<IEnumerable<MemberSelectListViewModel>>(members);
        }
    }
}
