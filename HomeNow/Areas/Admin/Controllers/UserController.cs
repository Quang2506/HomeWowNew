using Core.ViewModels.Admin;
using Data;
using HomeNow.Filters;
using Services.Implementations;
using Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace HomeNow.Areas.Admin.Controllers
{
    [AdminAuthorize]
    public class UserController : Controller
    {
        private const int DefaultPageSize = 20;

        private static string Nz(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        private static string NormalizeStatus(string value)
        {
            value = Nz(value).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(value)) return "active";

            switch (value)
            {
                case "pending":
                case "active":
                case "blocked":
                    return value;
                default:
                    return value;
            }
        }

        private static string NormalizeRole(string value)
        {
            value = Nz(value).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(value)) return "landlord";

            switch (value)
            {
                case "user":
                case "admin":
                case "landlord":
                    return value;
                default:
                    return value;
            }
        }

        public ActionResult Index(string q, string status, string role, int page = 1)
        {
            if (page < 1) page = 1;

            using (var db = new AppDbContext())
            {
                var where = new StringBuilder(" WHERE 1=1 ");
                var args = new List<object>();

                q = Nz(q);
                status = Nz(status);
                role = Nz(role);

                if (!string.IsNullOrWhiteSpace(q))
                {
                    var like1 = "%" + q + "%";
                    where.AppendFormat(" AND (COALESCE(u.email,'') ILIKE @p{0} OR COALESCE(u.phone_number,'') ILIKE @p{1} OR COALESCE(u.display_name,'') ILIKE @p{2}) ",
                        args.Count, args.Count + 1, args.Count + 2);
                    args.Add(like1);
                    args.Add(like1);
                    args.Add(like1);
                }

                if (!string.IsNullOrWhiteSpace(status))
                {
                    where.AppendFormat(" AND COALESCE(u.status,'pending') = @p{0} ", args.Count);
                    args.Add(status);
                }

                if (!string.IsNullOrWhiteSpace(role))
                {
                    where.AppendFormat(" AND COALESCE(u.role,'user') = @p{0} ", args.Count);
                    args.Add(role);
                }

                var countSql = "SELECT COUNT(1)::int FROM public.users u " + where;
                var totalRows = db.Database.SqlQuery<int>(countSql, args.ToArray()).FirstOrDefault();
                var totalPages = Math.Max(1, (int)Math.Ceiling(totalRows / (double)DefaultPageSize));
                if (page > totalPages) page = totalPages;

                var listArgs = new List<object>(args)
                {
                    DefaultPageSize,
                    (page - 1) * DefaultPageSize
                };

                var listSql = @"
SELECT
    u.id AS Id,
    COALESCE(u.email,'') AS Email,
    COALESCE(u.phone_number,'') AS PhoneNumber,
    COALESCE(u.display_name,'') AS DisplayName,
    COALESCE(u.google_id,'') AS GoogleId,
    COALESCE(u.status,'pending') AS Status,
    COALESCE(u.role,'user') AS Role,
    u.email_verified AS EmailVerified,
    u.created_at AS CreatedAt,
    CASE WHEN LOWER(COALESCE(u.role,'')) = 'landlord' THEN TRUE ELSE FALSE END AS IsLandlord,
    CASE
        WHEN LOWER(COALESCE(u.role,'')) = 'landlord'
            THEN (SELECT COUNT(1)::int FROM public.properties p WHERE p.owner_id = u.id)
        ELSE 0
    END AS PropertyQty
FROM public.users u
" + where + @"
ORDER BY u.created_at DESC, u.id DESC
LIMIT @p" + args.Count + " OFFSET @p" + (args.Count + 1);

                var items = db.Database.SqlQuery<UserAdminListItemVm>(listSql, listArgs.ToArray()).ToList();

                var statsSql = @"
SELECT
    COUNT(1)::int AS TotalUsers,
    SUM(CASE WHEN COALESCE(role,'user') = 'admin' THEN 1 ELSE 0 END)::int AS AdminUsers,
    SUM(CASE WHEN COALESCE(status,'pending') = 'active' THEN 1 ELSE 0 END)::int AS ActiveUsers,
    SUM(CASE WHEN email_verified = TRUE THEN 1 ELSE 0 END)::int AS VerifiedUsers
FROM public.users";

                var stats = db.Database.SqlQuery<UserAdminStatsVm>(statsSql).FirstOrDefault() ?? new UserAdminStatsVm();

                var vm = new UserAdminIndexVm
                {
                    Items = items,
                    Stats = stats,
                    Q = q,
                    Status = status,
                    Role = role,
                    Page = page,
                    PageSize = DefaultPageSize,
                    TotalRows = totalRows,
                    TotalPages = totalPages
                };

                return View(vm);
            }
        }

        [HttpGet]
        public ActionResult LandlordProperties(int id)
        {
            using (var db = new AppDbContext())
            {
                var ownerSql = @"
SELECT
    u.id AS OwnerId,
    COALESCE(u.display_name,'') AS OwnerName,
    COALESCE(u.email,'') AS OwnerEmail,
    COALESCE(u.phone_number,'') AS OwnerPhone,
    COALESCE(u.role,'user') AS OwnerRole,
    COALESCE(u.status,'pending') AS OwnerStatus,
    CASE WHEN LOWER(COALESCE(u.role,'')) = 'landlord' THEN TRUE ELSE FALSE END AS IsLandlord,
    CASE
        WHEN LOWER(COALESCE(u.role,'')) = 'landlord'
            THEN (SELECT COUNT(1)::int FROM public.properties p WHERE p.owner_id = u.id)
        ELSE 0
    END AS PropertyQty
FROM public.users u
WHERE u.id = @p0";

                var vm = db.Database.SqlQuery<UserPropertyListVm>(ownerSql, id).FirstOrDefault();
                if (vm == null) return HttpNotFound();

                vm.Items = new List<UserOwnedPropertyItemVm>();

                if (!vm.IsLandlord)
                {
                    return View(vm);
                }

                var propertySql = @"
SELECT
    p.property_id AS PropertyId,
    p.owner_id AS OwnerId,
    COALESCE(p.title,'') AS Title,
    COALESCE(p.listing_type,'') AS ListingType,
    COALESCE(p.property_type,'') AS PropertyType,
    COALESCE(p.status,'') AS Status,
    p.price AS Price,
    p.area_sqm AS AreaSqm,
    COALESCE(p.address_line,'') AS AddressLine,
    COALESCE(c.name_vi, c.name_en, c.name_zh, '') AS CityName,
    COALESCE(w.name_with_type, w.name, '') AS WardName,
    COALESCE(p.is_vr_available, FALSE) AS IsVrAvailable,
    COALESCE(p.cover_image_url,'') AS CoverImageUrl,
    CASE
        WHEN COALESCE(p.is_vr_available, FALSE) = TRUE AND COALESCE(p.cover_image_url,'') <> '' THEN N'Ảnh thường + VR'
        WHEN COALESCE(p.is_vr_available, FALSE) = TRUE THEN N'VR'
        ELSE N'Ảnh thường'
    END AS Service,
    COALESCE(p.view_count, 0) AS ViewCount,
    CASE WHEN COALESCE(p.is_featured,0) > 0 THEN TRUE ELSE FALSE END AS IsFeatured,
    (SELECT COUNT(1)::int FROM public.leads l WHERE l.property_id = p.property_id) AS LeadQty,
    (SELECT COUNT(1)::int FROM public.favorites f WHERE f.property_id = p.property_id) AS FavoriteQty,
    p.created_at AS CreatedAt
FROM public.properties p
LEFT JOIN public.cities c ON p.city_id = c.city_id
LEFT JOIN public.wards w ON p.ward_id = w.id
WHERE p.owner_id = @p0
ORDER BY p.created_at DESC, p.property_id DESC";

                vm.Items = db.Database.SqlQuery<UserOwnedPropertyItemVm>(propertySql, id).ToList();

                return View(vm);
            }
        }

        [HttpGet]
        public ActionResult PropertyDetail(int id, int? ownerId)
        {
            using (var db = new AppDbContext())
            {
                var sql = @"
SELECT
    p.property_id AS PropertyId,
    p.owner_id AS OwnerId,
    COALESCE(u.display_name,'') AS OwnerName,
    COALESCE(u.email,'') AS OwnerEmail,
    COALESCE(u.phone_number,'') AS OwnerPhone,

    COALESCE(p.title,'') AS Title,
    COALESCE(p.listing_type,'') AS ListingType,
    COALESCE(p.property_type,'') AS PropertyType,
    COALESCE(p.status,'') AS Status,

    p.price AS Price,
    p.area_sqm AS AreaSqm,

    COALESCE(p.address_line,'') AS AddressLine,
    COALESCE(c.name_vi, c.name_en, c.name_zh, '') AS CityName,
    COALESCE(w.name_with_type, w.name, '') AS WardName,

    COALESCE(p.is_vr_available, FALSE) AS IsVrAvailable,
    COALESCE(p.cover_image_url,'') AS CoverImageUrl,
    CASE
        WHEN COALESCE(p.is_vr_available, FALSE) = TRUE AND COALESCE(p.cover_image_url,'') <> '' THEN N'Ảnh thường + VR'
        WHEN COALESCE(p.is_vr_available, FALSE) = TRUE THEN N'VR'
        ELSE N'Ảnh thường'
    END AS Service,

    CASE WHEN COALESCE(p.is_featured,0) > 0 THEN TRUE ELSE FALSE END AS IsFeatured,
    COALESCE(p.view_count, 0) AS ViewCount,

    COALESCE(p.description,'') AS Description,
    COALESCE(p.amenities,'') AS Amenities,
    COALESCE(p.infor_property,'') AS InforProperty,

    (SELECT COUNT(1)::int FROM public.leads l WHERE l.property_id = p.property_id) AS LeadQty,
    (SELECT COUNT(1)::int FROM public.favorites f WHERE f.property_id = p.property_id) AS FavoriteQty,

    p.created_at AS CreatedAt,
    p.updated_at AS UpdatedAt
FROM public.properties p
LEFT JOIN public.users u ON p.owner_id = u.id
LEFT JOIN public.cities c ON p.city_id = c.city_id
LEFT JOIN public.wards w ON p.ward_id = w.id
WHERE p.property_id = @p0";

                var vm = db.Database.SqlQuery<UserPropertyDetailVm>(sql, id).FirstOrDefault();
                if (vm == null) return HttpNotFound();

                if (ownerId.HasValue && ownerId.Value > 0)
                {
                    ViewBag.OwnerId = ownerId.Value;
                }
                else
                {
                    ViewBag.OwnerId = vm.OwnerId;
                }

                return View(vm);
            }
        }

        [HttpGet]
        public ActionResult Create(long? sourceLeadId = null)
        {
            var vm = new UserEditVm
            {
                Status = "active",
                Role = "landlord",
                EmailVerified = true
            };

            LoadLeadToCreateUser(vm, sourceLeadId);
            return View("Edit", vm);
        }

        [HttpGet]
        public ActionResult Edit(int id)
        {
            using (var db = new AppDbContext())
            {
                var sql = @"
                SELECT
                    id AS Id,
                    email AS Email,
                    phone_number AS PhoneNumber,
                    google_id AS GoogleId,
                    display_name AS DisplayName,
                    COALESCE(status,'active') AS Status,
                    COALESCE(role,'landlord') AS Role,
                    email_verified AS EmailVerified,
                    created_at AS CreatedAt,
                    last_login_at AS LastLoginAt,
                    email_verified_at AS EmailVerifiedAt,
                    CASE WHEN COALESCE(password_hash,'') <> '' THEN TRUE ELSE FALSE END AS HasPassword
                FROM public.users
                WHERE id = @p0";

                var vm = db.Database.SqlQuery<UserEditVm>(sql, id).FirstOrDefault();
                if (vm == null) return HttpNotFound();

                vm.Status = string.IsNullOrWhiteSpace(vm.Status) ? "active" : NormalizeStatus(vm.Status);
                vm.Role = string.IsNullOrWhiteSpace(vm.Role) ? "landlord" : NormalizeRole(vm.Role);

                return View(vm);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(UserEditVm model, long? sourceLeadId)
        {
            NormalizeInput(model);
            ValidateBusiness(model);

            var isLandlord = IsLandlordRole(model != null ? model.Role : null);

            if (!ModelState.IsValid)
            {
                LoadLeadToCreateUser(model, sourceLeadId);
                return View("Edit", model);
            }

            using (var db = new AppDbContext())
            {
                if (!isLandlord)
                {
                    if (IsDuplicateEmail(db, model.Email, null))
                    {
                        ModelState.AddModelError("Email", "Email này đã tồn tại.");
                    }

                    if (IsDuplicatePhone(db, model.PhoneNumber, null))
                    {
                        ModelState.AddModelError("PhoneNumber", "Số điện thoại này đã tồn tại.");
                    }
                }

                if (!ModelState.IsValid)
                {
                    LoadLeadToCreateUser(model, sourceLeadId);
                    return View("Edit", model);
                }

                var sql = @"
INSERT INTO public.users
(
    email,
    phone_number,
    google_id,
    display_name,
    status,
    role,
    email_verified,
    email_verified_at,
    created_at
)
VALUES
(
    NULLIF(@p0,''),
    NULLIF(@p1,''),
    NULLIF(@p2,''),
    NULLIF(@p3,''),
    @p4,
    @p5,
    @p6,
    @p7,
    NOW()
)
RETURNING id";

                var newUserId = db.Database.SqlQuery<int>(
                    sql,
                    Nz(model.Email),
                    Nz(model.PhoneNumber),
                    Nz(model.GoogleId),
                    Nz(model.DisplayName),
                    model.Status,
                    model.Role,
                    model.EmailVerified,
                    model.EmailVerified ? (object)DateTime.UtcNow : DBNull.Value
                ).FirstOrDefault();

                if (sourceLeadId.HasValue && sourceLeadId.Value > 0 && newUserId > 0)
                {
                    ILeadService leadService = new LeadService();
                    await leadService.AttachUserAsync(sourceLeadId.Value, newUserId);

                    TempData["ok"] = "Đã tạo user và gắn vào yêu cầu đăng tin.";
                    return RedirectToAction("Detail", "Lead", new { area = "Admin", id = sourceLeadId.Value });
                }
            }

            TempData["ok"] = "Đã tạo user mới thành công.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(UserEditVm model)
        {
            NormalizeInput(model);

            if (!model.Id.HasValue || model.Id.Value <= 0)
            {
                return HttpNotFound();
            }

            ValidateBusiness(model);

            var isLandlord = IsLandlordRole(model != null ? model.Role : null);

            using (var db = new AppDbContext())
            {
                var exists = db.Database.SqlQuery<int>(
                    "SELECT COUNT(1)::int FROM public.users WHERE id = @p0",
                    model.Id.Value).FirstOrDefault();

                if (exists <= 0)
                {
                    return HttpNotFound();
                }

                if (!isLandlord)
                {
                    if (IsDuplicateEmail(db, model.Email, model.Id.Value))
                    {
                        ModelState.AddModelError("Email", "Email này đã tồn tại.");
                    }

                    if (IsDuplicatePhone(db, model.PhoneNumber, model.Id.Value))
                    {
                        ModelState.AddModelError("PhoneNumber", "Số điện thoại này đã tồn tại.");
                    }
                }

                if (!ModelState.IsValid)
                {
                    model.CreatedAt = db.Database.SqlQuery<DateTime?>(
                        "SELECT created_at FROM public.users WHERE id = @p0",
                        model.Id.Value).FirstOrDefault();

                    model.LastLoginAt = db.Database.SqlQuery<DateTime?>(
                        "SELECT last_login_at FROM public.users WHERE id = @p0",
                        model.Id.Value).FirstOrDefault();

                    model.EmailVerifiedAt = db.Database.SqlQuery<DateTime?>(
                        "SELECT email_verified_at FROM public.users WHERE id = @p0",
                        model.Id.Value).FirstOrDefault();

                    model.HasPassword = db.Database.SqlQuery<bool>(
                        "SELECT CASE WHEN COALESCE(password_hash,'') <> '' THEN TRUE ELSE FALSE END FROM public.users WHERE id = @p0",
                        model.Id.Value).FirstOrDefault();

                    return View(model);
                }

                var sql = @"
UPDATE public.users
SET
    email = NULLIF(@p0,''),
    phone_number = NULLIF(@p1,''),
    google_id = NULLIF(@p2,''),
    display_name = NULLIF(@p3,''),
    status = @p4,
    role = @p5,
    email_verified = @p6,
    email_verified_at = CASE
        WHEN @p6 = TRUE AND email_verified_at IS NULL THEN @p7
        WHEN @p6 = FALSE THEN NULL
        ELSE email_verified_at
    END
WHERE id = @p8";

                db.Database.ExecuteSqlCommand(
                    sql,
                    Nz(model.Email),
                    Nz(model.PhoneNumber),
                    Nz(model.GoogleId),
                    Nz(model.DisplayName),
                    model.Status,
                    model.Role,
                    model.EmailVerified,
                    model.EmailVerified ? (object)DateTime.UtcNow : DBNull.Value,
                    model.Id.Value);
            }

            TempData["ok"] = "Đã cập nhật user thành công.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult QuickStatus(int id, string status)
        {
            status = NormalizeStatus(status);
            using (var db = new AppDbContext())
            {
                db.Database.ExecuteSqlCommand(
                    "UPDATE public.users SET status = @p0 WHERE id = @p1",
                    status,
                    id);
            }

            TempData["ok"] = "Đã cập nhật trạng thái user.";
            return RedirectToAction("Index");
        }

        private void LoadLeadToCreateUser(UserEditVm vm, long? sourceLeadId)
        {
            ViewBag.SourceLeadId = sourceLeadId;

            if (!sourceLeadId.HasValue || sourceLeadId.Value <= 0)
                return;

            using (var db = new AppDbContext())
            {
                var lead = db.Leads.AsNoTracking()
                    .FirstOrDefault(x => x.LeadId == sourceLeadId.Value && x.LeadType == "landlord_request");

                if (lead == null)
                    return;

                if (string.IsNullOrWhiteSpace(vm.DisplayName))
                {
                    vm.DisplayName = Nz(lead.GuestName);
                }

                if (string.IsNullOrWhiteSpace(vm.PhoneNumber))
                {
                    vm.PhoneNumber = Nz(lead.GuestPhone);
                }

                ViewBag.SourceLeadGuestName = lead.GuestName;
                ViewBag.SourceLeadGuestPhone = lead.GuestPhone;
                ViewBag.SourceLeadAddress = lead.PropertyAddress;
            }
        }

        private static void NormalizeInput(UserEditVm model)
        {
            if (model == null) return;

            model.Email = Nz(model.Email).ToLowerInvariant();
            model.PhoneNumber = Nz(model.PhoneNumber);
            model.GoogleId = Nz(model.GoogleId);
            model.DisplayName = Nz(model.DisplayName);
            model.Status = NormalizeStatus(model.Status);
            model.Role = NormalizeRole(model.Role);
        }

        private static bool IsLandlordRole(string role)
        {
            return string.Equals(Nz(role), "landlord", StringComparison.OrdinalIgnoreCase);
        }

        private void ValidateBusiness(UserEditVm model)
        {
            if (model == null)
            {
                ModelState.AddModelError(string.Empty, "Dữ liệu không hợp lệ.");
                return;
            }

            if (IsLandlordRole(model.Role))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(model.Email) && string.IsNullOrWhiteSpace(model.PhoneNumber))
            {
                ModelState.AddModelError(string.Empty, "Cần nhập ít nhất Email hoặc Số điện thoại.");
            }

            if (string.IsNullOrWhiteSpace(model.DisplayName))
            {
                ModelState.AddModelError("DisplayName", "Vui lòng nhập tên hiển thị.");
            }

            if (string.IsNullOrWhiteSpace(model.Status))
            {
                ModelState.AddModelError("Status", "Vui lòng chọn trạng thái.");
            }

            if (string.IsNullOrWhiteSpace(model.Role))
            {
                ModelState.AddModelError("Role", "Vui lòng chọn vai trò.");
            }
        }

        private static bool IsDuplicateEmail(AppDbContext db, string email, int? excludeId)
        {
            email = Nz(email);
            if (string.IsNullOrWhiteSpace(email)) return false;

            if (excludeId.HasValue)
            {
                var sql = @"SELECT COUNT(1)::int
FROM public.users
WHERE email IS NOT NULL
  AND email <> ''
  AND lower(email) = lower(@p0)
  AND id <> @p1";

                return db.Database.SqlQuery<int>(sql, email, excludeId.Value).FirstOrDefault() > 0;
            }
            else
            {
                var sql = @"SELECT COUNT(1)::int
FROM public.users
WHERE email IS NOT NULL
  AND email <> ''
  AND lower(email) = lower(@p0)";

                return db.Database.SqlQuery<int>(sql, email).FirstOrDefault() > 0;
            }
        }

        private static bool IsDuplicatePhone(AppDbContext db, string phone, int? excludeId)
        {
            phone = Nz(phone);
            if (string.IsNullOrWhiteSpace(phone)) return false;

            if (excludeId.HasValue)
            {
                var sql = @"SELECT COUNT(1)::int
FROM public.users
WHERE phone_number IS NOT NULL
  AND phone_number <> ''
  AND phone_number = @p0
  AND id <> @p1";

                return db.Database.SqlQuery<int>(sql, phone, excludeId.Value).FirstOrDefault() > 0;
            }
            else
            {
                var sql = @"SELECT COUNT(1)::int
FROM public.users
WHERE phone_number IS NOT NULL
  AND phone_number <> ''
  AND phone_number = @p0";

                return db.Database.SqlQuery<int>(sql, phone).FirstOrDefault() > 0;
            }
        }
    }
}