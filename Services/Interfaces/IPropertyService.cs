using System.Collections.Generic;
using System.Threading.Tasks;
using Core.Models;
using Core.ViewModels;
using Core.ViewModels.Admin;

namespace Services.Interfaces
{
    public interface IPropertyService
    {
        // ===== USER =====
        Task<List<PropertyListViewModel>> SearchAsync(
            string langCode,
            string listingType,
            int? cityId,
            int? wardId,
            string priceRange,
            string propertyType,
            string keyword);

        Task<PagedResult<PropertyListViewModel>> SearchPagedAsync(
            string langCode,
            string listingType,
            int? cityId,
            int? wardId,
            string priceRange,
            string propertyType,
            string keyword,
            int page,
            int pageSize);

        Task<Property> GetByIdAsync(int id);
        Task<List<PropertyListViewModel>> GetHomeFeaturedAsync(string langCode, string listingType, int take);

        // ===== ADMIN =====
        Task<List<PropertyListViewModel>> AdminSearchAsync(
            string q,
            int? cityId,
            int? wardId,
            string status,
            string listingType,
            string langCode);

        Task<PropertyEditVm> AdminGetEditVmAsync(int id, string langCode = "vi-VN");

        Task<int> AdminCreateAsync(PropertyEditVm vm, string createdBy);

        Task AdminUpdateAsync(PropertyEditVm vm, string updatedBy);

        Task AdminDeleteAsync(int id);
    }
}