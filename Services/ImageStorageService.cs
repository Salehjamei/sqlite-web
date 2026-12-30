using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace sqlite_web.Services
{
    // سرویس مرکزی مدیریت، اعتبارسنجی فرمت و حجم، فشرده‌سازی و ذخیره‌سازی تصاویر (متصل به کلاس پایه امنیتی)
    public class ImageStorageService : BaseSecureService
    {
        // تزریق محیط میزبانی وب جهت دسترسی به مسیر فیزیکی پوشه wwwroot
        private readonly IWebHostEnvironment _webHostEnvironment;

        // سقف مجاز حجم فایل ورودی معادل ۲۰۰ مگابایت
        private const long MaxAllowedFileSizeBytes = 200L * 1024 * 1024;

        // لیست پسوندهای تصویری مجاز جهت جلوگیری از آپلود ویدیو یا فایل‌های غیرتصویری
        private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp"
        };

        // سازنده سرویس و ارسال وابستگی‌های زیرساختی به کلاس پایه امنیتی BaseSecureService
        public ImageStorageService(
            IServiceScopeFactory scopeFactory,
            NotificationLogService notificationLogService,
            SystemErrorLoggerService errorLogger,
            IWebHostEnvironment webHostEnvironment)
            : base(scopeFactory, notificationLogService, errorLogger)
        {
            _webHostEnvironment = webHostEnvironment;
        }

        // اعتبارسنجی نوع فایل تصویری، کاهش ابعاد به حداکثر ۵۰۰×۵۰۰، فشرده‌سازی JPEG و ذخیره ایمن در wwwroot
        public async Task<(bool Success, string ImageUrl, string ErrorKey)> SaveCompressedImageAsync(
            IBrowserFile? file,
            string subFolder,
            string filePrefix,
            string? previousImageUrl = null,
            string currentLanguage = "fa",
            int? actorAdminId = null,
            string? actorAdminUsername = null)
        {
            if (file == null) return (false, string.Empty, string.Empty);

            try
            {
                // بررسی پسوند و نوع MIME فایل پیش از هرگونه پردازش جهت جلوگیری از انتخاب ویدیو یا فایل نامعتبر
                string extension = Path.GetExtension(file.Name ?? string.Empty);
                bool isValidMime = !string.IsNullOrWhiteSpace(file.ContentType) &&
                                   file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

                if (!isValidMime || string.IsNullOrWhiteSpace(extension) || !AllowedImageExtensions.Contains(extension))
                {
                    return (false, string.Empty, "PCal_AdminModal_ImageFormatError");
                }

                // بررسی عدم عبور حجم فایل انتخاب‌شده از سقف مجاز ۲۰۰ مگابایت
                if (file.Size > MaxAllowedFileSizeBytes)
                {
                    return (false, string.Empty, "PCal_AdminModal_ImageSizeError");
                }

                // راستی‌آزمایی مجوز ادمین فعال از طریق متد مرکزی کلاس پایه پیش از نوشتن فایل روی دیسک سرور
                var (authorized, relativeUrl) = await ExecuteAuthorizedAsync(
                    actorAdminId,
                    AdminPermissionType.AnyAuthorizedAdmin,
                    async (_, _) =>
                    {
                        string targetDirectory = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", subFolder);
                        if (!Directory.Exists(targetDirectory))
                        {
                            Directory.CreateDirectory(targetDirectory);
                        }

                        // کاهش ابعاد تصویر به حداکثر ۵۰۰ در ۵۰۰ پیکسل و تبدیل به فرمت بهینه JPEG
                        var compressedFile = await file.RequestImageFileAsync("image/jpeg", 500, 500);

                        string uniqueFileName = $"{filePrefix}_{Guid.NewGuid():N}.jpg";
                        string fullFilePath = Path.Combine(targetDirectory, uniqueFileName);

                        await using var fileStream = new FileStream(fullFilePath, FileMode.Create);
                        await compressedFile.OpenReadStream(maxAllowedSize: MaxAllowedFileSizeBytes).CopyToAsync(fileStream);

                        // حذف تصویر قدیمی تنها پس از ذخیره موفق تصویر جدید روی دیسک
                        DeleteImageFile(previousImageUrl);

                        return $"/uploads/{subFolder}/{uniqueFileName}";
                    },
                    sourceLocation: $"ImageStorageService.SaveCompressedImageAsync({subFolder})");

                if (!authorized || string.IsNullOrEmpty(relativeUrl))
                {
                    return (false, string.Empty, "PCal_AdminPanel_NoPermissionTitle");
                }

                return (true, relativeUrl, string.Empty);
            }
            catch (Exception ex)
            {
                if (ex is TaskCanceledException || ex is OperationCanceledException)
                {
                    return (false, string.Empty, "PCal_AdminModal_ImageFormatError");
                }

                await _errorLogger.LogBackendErrorAsync($"ImageStorageService.SaveCompressedImageAsync({subFolder})", ex, actorAdminId, actorAdminUsername ?? "System", null, currentLanguage);
                return (false, string.Empty, "PCal_AdminModal_ImageFormatError");
            }
        }

        // حذف ایمن فایل تصویر از روی دیسک سرور بر اساس مسیر نسبی ذخیره‌شده در دیتابیس
        public void DeleteImageFile(string? imageUrl)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(imageUrl) || !imageUrl.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
                    return;

                string relativePath = imageUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                string fullPath = Path.Combine(_webHostEnvironment.WebRootPath, relativePath);
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                }
            }
            catch { }
        }
    }
}
