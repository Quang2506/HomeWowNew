using System;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Core.Models;
using Core.ViewModels.Admin;
using Data;
using Services.Interfaces;

namespace Services.Implementations
{
    public class LeadService : ILeadService
    {
        private readonly AppDbContext _db;

        public LeadService()
        {
            _db = new AppDbContext();
        }

        public async Task<long> CreateLandlordRequestAsync(Lead lead)
        {
            lead.GuestName = (lead.GuestName ?? "").Trim();
            lead.GuestPhone = (lead.GuestPhone ?? "").Trim();
            lead.PropertyAddress = (lead.PropertyAddress ?? "").Trim();
            lead.CustomerNotes = (lead.CustomerNotes ?? "").Trim();

            lead.LeadType = "landlord_request";
            lead.Status = "new";
            lead.CreatedAt = DateTime.UtcNow;

            _db.Leads.Add(lead);
            await _db.SaveChangesAsync();

            return lead.LeadId;
        }

        public async Task<LeadAdminIndexVm> AdminSearchAsync(
            string status = null,
            string keyword = null,
            DateTime? dateFrom = null,
            DateTime? dateTo = null)
        {
            var query = _db.Leads.AsNoTracking()
                .Where(x => x.LeadType == "landlord_request");

            status = (status ?? "").Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(x => x.Status == status);
            }

            keyword = (keyword ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    (x.GuestName ?? "").Contains(keyword) ||
                    (x.GuestPhone ?? "").Contains(keyword) ||
                    (x.PropertyAddress ?? "").Contains(keyword) ||
                    (x.CustomerNotes ?? "").Contains(keyword));
            }

            if (dateFrom.HasValue)
            {
                var from = dateFrom.Value.Date;
                query = query.Where(x => x.CreatedAt >= from);
            }

            if (dateTo.HasValue)
            {
                var to = dateTo.Value.Date.AddDays(1);
                query = query.Where(x => x.CreatedAt < to);
            }

            var data = await query
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync();

            var userIds = data.Where(x => x.UserId.HasValue).Select(x => x.UserId.Value).Distinct().ToList();
            var propertyIds = data.Where(x => x.PropertyId.HasValue).Select(x => x.PropertyId.Value).Distinct().ToList();

            var users = await _db.Users.AsNoTracking()
                .Where(x => userIds.Contains(x.Id))
                .ToListAsync();

            var properties = await _db.Properties.AsNoTracking()
                .Where(x => propertyIds.Contains(x.PropertyId))
                .ToListAsync();

            return new LeadAdminIndexVm
            {
                Status = status,
                Keyword = keyword,
                DateFrom = dateFrom,
                DateTo = dateTo,
                Items = data.Select(x => new LeadAdminListItemVm
                {
                    LeadId = x.LeadId,
                    GuestName = x.GuestName,
                    GuestPhone = x.GuestPhone,
                    PropertyAddress = x.PropertyAddress,
                    CustomerNotes = x.CustomerNotes,
                    PreferredDate = x.PreferredDate,
                    Status = x.Status,
                    CreatedAt = x.CreatedAt,
                    UserId = x.UserId,
                    UserDisplayName = BuildUserText(users.FirstOrDefault(u => u.Id == x.UserId)),
                    PropertyId = x.PropertyId,
                    PropertyDisplayName = BuildPropertyText(properties.FirstOrDefault(p => p.PropertyId == x.PropertyId))
                }).ToList()
            };
        }

        public async Task<LeadAdminDetailVm> AdminGetDetailAsync(long leadId)
        {
            var x = await _db.Leads.AsNoTracking()
                .FirstOrDefaultAsync(a => a.LeadId == leadId && a.LeadType == "landlord_request");

            if (x == null)
                return null;

            User user = null;
            Property property = null;

            if (x.UserId.HasValue)
            {
                user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(a => a.Id == x.UserId.Value);
            }

            if (x.PropertyId.HasValue)
            {
                property = await _db.Properties.AsNoTracking().FirstOrDefaultAsync(a => a.PropertyId == x.PropertyId.Value);
            }

            return new LeadAdminDetailVm
            {
                LeadId = x.LeadId,
                LeadType = x.LeadType,
                GuestName = x.GuestName,
                GuestPhone = x.GuestPhone,
                PropertyAddress = x.PropertyAddress,
                CustomerNotes = x.CustomerNotes,
                PreferredDate = x.PreferredDate,
                Status = x.Status,
                CreatedAt = x.CreatedAt,
                UserId = x.UserId,
                UserDisplayName = BuildUserText(user),
                PropertyId = x.PropertyId,
                PropertyDisplayName = BuildPropertyText(property)
            };
        }

        public async Task<bool> UpdateStatusAsync(long leadId, string status)
        {
            status = (status ?? "").Trim().ToLowerInvariant();
            var allowed = new[] { "new", "contacted", "converted", "closed" };
            if (!allowed.Contains(status))
                return false;

            var lead = await _db.Leads.FirstOrDefaultAsync(x => x.LeadId == leadId && x.LeadType == "landlord_request");
            if (lead == null)
                return false;

            lead.Status = status;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> AttachUserAsync(long leadId, int userId)
        {
            if (userId <= 0)
                return false;

            var lead = await _db.Leads.FirstOrDefaultAsync(x => x.LeadId == leadId && x.LeadType == "landlord_request");
            if (lead == null)
                return false;

            var user = await _db.Users.FirstOrDefaultAsync(x => x.Id == userId);
            if (user == null)
                return false;

            lead.UserId = userId;

            if (string.Equals((lead.Status ?? "").Trim(), "new", StringComparison.OrdinalIgnoreCase))
            {
                lead.Status = "contacted";
            }

            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(long leadId)
        {
            var lead = await _db.Leads.FirstOrDefaultAsync(x => x.LeadId == leadId && x.LeadType == "landlord_request");
            if (lead == null)
                return false;

            _db.Leads.Remove(lead);
            await _db.SaveChangesAsync();
            return true;
        }

        private static string BuildUserText(User user)
        {
            if (user == null)
                return "";

            if (!string.IsNullOrWhiteSpace(user.DisplayName) && !string.IsNullOrWhiteSpace(user.Email))
                return user.DisplayName + " (" + user.Email + ")";

            if (!string.IsNullOrWhiteSpace(user.DisplayName))
                return user.DisplayName;

            if (!string.IsNullOrWhiteSpace(user.Email))
                return user.Email;

            if (!string.IsNullOrWhiteSpace(user.PhoneNumber))
                return user.PhoneNumber;

            return "User #" + user.Id.ToString(CultureInfo.InvariantCulture);
        }

        private static string BuildPropertyText(Property property)
        {
            if (property == null)
                return "";

            if (!string.IsNullOrWhiteSpace(property.Title))
                return property.Title;

            if (!string.IsNullOrWhiteSpace(property.AddressLine))
                return property.AddressLine;

            return "Property #" + property.PropertyId.ToString(CultureInfo.InvariantCulture);
        }
    }
}