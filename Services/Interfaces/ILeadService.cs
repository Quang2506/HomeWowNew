using System;
using System.Threading.Tasks;
using Core.Models;
using Core.ViewModels.Admin;

namespace Services.Interfaces
{
    public interface ILeadService
    {
        Task<long> CreateLandlordRequestAsync(Lead lead);

        Task<LeadAdminIndexVm> AdminSearchAsync(
            string status = null,
            string keyword = null,
            DateTime? dateFrom = null,
            DateTime? dateTo = null);

        Task<LeadAdminDetailVm> AdminGetDetailAsync(long leadId);

        Task<bool> UpdateStatusAsync(long leadId, string status);

        Task<bool> AttachUserAsync(long leadId, int userId);

        Task<bool> DeleteAsync(long leadId);
    }
}