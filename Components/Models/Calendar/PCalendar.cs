using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace sqlite_web.Components.Models.Calendar
{
    public class PCalendar
    {
        // نوع تقویم فعال سیستم: "Persian" (شمسی)، "Gregorian" (میلادی)، "Hijri" (هجری قمری)
        public string CalendarType { get; set; } = "Persian";

        // پراپرتی سازگار با بخش‌های قبلی جهت تشخیص تقویم شمسی
        public bool UsePersianCalendar
        {
            get => CalendarType == "Persian";
            set => CalendarType = value ? "Persian" : "Gregorian";
        }
        public string AttendanceValidationMessage { get; set; } = string.Empty;

        public string ManualInYear { get; set; } = "1405";
        public string ManualInMonth { get; set; } = "07";
        public string ManualInDay { get; set; } = "01";

        public string ManualOutYear { get; set; } = "1405";
        public string ManualOutMonth { get; set; } = "07";
        public string ManualOutDay { get; set; } = "01";

        // زبان پیش‌فرض سیستم (fa, en, tr, ar)
        public string CurrentLanguage { get; set; } = "fa";

        // موتور مترجم سراسری برای تمام کلمات کلیدی جدول اصلی، اعلانات و مودال‌ها
        public string Translate(string key)
        {
            var translations = new Dictionary<string, Dictionary<string, string>>
            {
                // لایوت هدر سایت
                { "KioskBtn", new Dictionary<string, string> { { "fa", "کیوسک تردد" }, { "en", "Attendance Kiosk" }, { "tr", "Geçiş Kiosku" }, { "ar", "جهاز الحضور" } } },
                { "PersonnelManagementBtn", new Dictionary<string, string> { { "fa", "مدیریت پرسنل" }, { "en", "Personnel Management" }, { "tr", "Personel Yönetimi" }, { "ar", "إدارة الموظفين" } } },
                { "LogoutBtn", new Dictionary<string, string> { { "fa", "خروج از پنل" }, { "en", "Logout Panel" }, { "tr", "Panelden Çıkış" }, { "ar", "تسجيل الخروج" } } },
                { "AdminDashboard", new Dictionary<string, string> { { "fa", "داشبورد مدیریت" }, { "en", "Admin Dashboard" }, { "tr", "Yönetim Paneli" }, { "ar", "لوحة التحكم" } } },
                { "UserPermissionsBtn", new Dictionary<string, string> { { "fa", "سطوح دسترسی" }, { "en", "User Permissions" }, { "tr", "Kullanıcı Yetkileri" }, { "ar", "صلاحيات الوصول" } } },

                // عناوین ریشه صفحه و جدول اصلی پرسنل
                { "AppTitle", new Dictionary<string, string> { { "fa", "مدیریت پرسنل و کارکردها" }, { "en", "Personnel Management" }, { "tr", "Personel Yönetimi" }, { "ar", "إدارة الموظفين والدوام" } } },
                { "ThPhoto", new Dictionary<string, string> { { "fa", "عکس" }, { "en", "Photo" }, { "tr", "Fotoğraf" }, { "ar", "الصورة" } } },
                { "ThName", new Dictionary<string, string> { { "fa", "نام و نام خانوادگی" }, { "en", "Full Name" }, { "tr", "Adı Soyadı" }, { "ar", "الاسم الكامل" } } },
                { "ThCode", new Dictionary<string, string> { { "fa", "کد ملی" }, { "en", "National Code" }, { "tr", "T.C. Kimlik No" }, { "ar", "الرقم الوطني" } } },
                { "ThPhone", new Dictionary<string, string> { { "fa", "شماره تماس" }, { "en", "Phone Number" }, { "tr", "Telefon No" }, { "ar", "رقم الهاتف" } } },
                { "ThReport", new Dictionary<string, string> { { "fa", "کارنامه تفکیکی" }, { "en", "Detailed Report" }, { "tr", "Detaylı Karne" }, { "ar", "سجل الدوام" } } },
                { "ThQuickAtt", new Dictionary<string, string> { { "fa", "وضعیت / تردد سریع" }, { "en", "Status / Quick Tracking" }, { "tr", "Durum / Hızlı Geçiş" }, { "ar", "الحالة / تسجيل سريع" } } },
                { "ThActions", new Dictionary<string, string> { { "fa", "عملیات پرونده" }, { "en", "Actions" }, { "tr", "İşlemler" }, { "ar", "الإجراءات" } } },

                // اعلان‌های پنل پرسنل، افزودن، ویرایش، ورود و خروج
                { "PCal_AdminPanel_EmpEditSuccess", new Dictionary<string, string> { { "fa", "مشخصات کارمند {0} با موفقیت ویرایش شد." }, { "en", "Employee {0} details updated successfully." }, { "tr", "{0} adlı personelin bilgileri başarıyla güncellendi." }, { "ar", "تم تعديل بيانات الموظف {0} بنجاح." } } },
                { "PCal_AdminPanel_EmpAddSuccess", new Dictionary<string, string> { { "fa", "کارمند جدید با نام {0} با موفقیت در سیستم ثبت شد." }, { "en", "New employee {0} added successfully." }, { "tr", "{0} adlı yeni personel sisteme başarıyla eklendi." }, { "ar", "تم تسجيل الموظف الجديد {0} في النظام بنجاح." } } },
                { "PCal_AdminPanel_EmpDeletedMsg", new Dictionary<string, string> { { "fa", "پرونده پرسنلی کارمند {0} با موفقیت حذف شد." }, { "en", "Employee {0} record deleted successfully." }, { "tr", "{0} adlı personelin dosyası silindi." }, { "ar", "تم حذف ملف الموظف {0} بنجاح." } } },
                { "PCal_AdminPanel_FastInSuccess", new Dictionary<string, string> { { "fa", "ورود سریع برای کارمند {0} با موفقیت ثبت شد." }, { "en", "Quick clock-in recorded for {0}." }, { "tr", "{0} için hızlı giriş kaydı oluşturuldu." }, { "ar", "تم تسجيل الدخول السريع للموظف {0} بنجاح." } } },
                { "PCal_AdminPanel_FastOutSuccess", new Dictionary<string, string> { { "fa", "خروج سریع برای کارمند {0} با موفقیت ثبت شد." }, { "en", "Quick clock-out recorded for {0}." }, { "tr", "{0} için hızlı çıkış kaydı oluşturuldu." }, { "ar", "تم تسجيل الخروج السريع للموظف {0} بنجاح." } } },

                // اعلان بخش کارنامه
                { "PCal_AdminPanel_AttDeletedMsg", new Dictionary<string, string> { { "fa", "رکورد تردد مربوط به کارمند {0} با موفقیت ابطال شد." }, { "en", "Attendance record for {0} successfully deleted." }, { "tr", "{0} adlı personelin geçiş kaydı başarıyla iptal edildi." }, { "ar", "تم إلغاء سجل حضور الموظف {0} بنجاح." } } },
                { "PCal_AdminPanel_ManualAddSuccess", new Dictionary<string, string> { { "fa", "تردد دستی جدید برای کارمند {0} با موفقیت ثبت شد." }, { "en", "Manual attendance record added for {0}." }, { "tr", "{0} için yeni manuel geçiş kaydı eklendi." }, { "ar", "تم إضافة سجل حضور يدوي جديد للموظف {0} بنجاح." } } },
                { "PCal_AdminPanel_ManualEditSuccess", new Dictionary<string, string> { { "fa", "ساعت کاری کارمند {0} با موفقیت ویرایش شد." }, { "en", "Working hours updated for {0}." }, { "tr", "{0} adlı personelin çalışma saatleri güncellendi." }, { "ar", "تم تعديل ساعات عمل الموظف {0} بنجاح." } } },
                                // مودال تنظیمات محاسباتی سرور
                { "SettingsTitle", new Dictionary<string, string> { { "fa", "⚙️ تنظیمات قوانین کاری و محاسبات سرور" }, { "en", "⚙️ Work Settings & Calculations" }, { "tr", "⚙️ Çalışma Ayarları & Hesaplamalar" }, { "ar", "⚙️ إعدادات قوانين العمل وحسابات الخادم" } } },
                { "StartTime", new Dictionary<string, string> { { "fa", "⏱️ شروع ساعت موظفی:" }, { "en", "⏱️ Regular Start Time:" }, { "tr", "⏱️ Mesai Başlangıç Saati:" }, { "ar", "⏱️ بداية الدوام الرسمي:" } } },
                { "EndTime", new Dictionary<string, string> { { "fa", "⏱️ پایان ساعت موظفی:" }, { "en", "⏱️ Regular End Time:" }, { "tr", "⏱️ Mesai Bitiş Saati:" }, { "ar", "⏱️ نهاية الدوام الرسمي:" } } },
                { "CalendarLang", new Dictionary<string, string> { { "fa", "🌐 نوع تقویم و زبان پیش‌فرض سیستم (ماندگار):" }, { "en", "🌐 Calendar & Language:" }, { "tr", "🌐 Takvim & Dil Seçeneği:" }, { "ar", "🌐 نوع التقويم واللغة الافتراضية:" } } },
                { "ThresholdLabel", new Dictionary<string, string> {
                    { "fa", "⚠️ فرجه مجاز تاخیر ورود در روز (دقیقه):" },
                    { "en", "⚠️ Allowed Daily Late Arrival Grace (Minutes):" },
                    { "tr", "⚠️ Günlük İzin Verilen Geç Kalma Süresi (Dakika):" },
                    { "ar", "⚠️ مهلة التأخير المسموحة يومياً عند الدخول (بالدقائق):" }} },
                { "ThresholdHelp", new Dictionary<string, string> {
                    { "fa", "* اگر پرسنل در روز غیرتعطیل دیرتر از ساعت شروع + این مقدار دقیقه ورود بزند، کل زمان تاخیر از اضافه کاری (و در صورت نبود اضافه کاری از موظفی) کسر می‌شود." },
                    { "en", "* On working days, if clock-in is later than start time + this grace period, total late minutes are deducted from overtime (or regular hours if no overtime)." },
                    { "tr", "* Çalışma günlerinde personel başlangıç saati + bu süreden daha geç giriş yaparsa, toplam gecikme süresi fazla mesaiden (yoksa normal mesaiden) düşülür." },
                    { "ar", "* في أيام العمل، إذا سجل الموظف الدخول متأخراً عن وقت البدء + هذه المهلة، يُخصم إجمالي التأخير من العمل الإضافي (أو من الدوام الرسمي إن لم يوجد)." }}},
                { "OffDaysTitle", new Dictionary<string, string> { { "fa", "📅 تعیین روزهای تعطیل هفته (۱۰۰٪ اضافه کاری):" }, { "en", "📅 Define Weekly Off-Days (100% Overtime):" }, { "tr", "📅 Haftalık Tatil Günlerini Belirle (%100 Fazla Mesai):" }, { "ar", "📅 تحديد أيام العطلة الأسبوعية (١٠٠٪ عمل إضافي):" } } },
                { "SaveBtn", new Dictionary<string, string> { { "fa", "💾 ذخیره تنظیمات در سرور" }, { "en", "💾 Save Settings on Server" }, { "tr", "💾 Ayarları Sunucuya Kaydet" }, { "ar", "💾 حفظ الإعدادات في الخادم" } } },
                { "CancelBtn", new Dictionary<string, string> { { "fa", "انصراف" }, { "en", "Cancel" }, { "tr", "İptal" }, { "ar", "إلغاء" } } },

                // روزهای هفته درون مودال تنظیمات
                { "Saturday", new Dictionary<string, string> { { "fa", "شنبه" }, { "en", "Saturday" }, { "tr", "Cumartesi" }, { "ar", "السبت" } } },
                { "Sunday", new Dictionary<string, string> { { "fa", "یکشنبه" }, { "en", "Sunday" }, { "tr", "Pazar" }, { "ar", "الأحد" } } },
                { "Monday", new Dictionary<string, string> { { "fa", "دوشنبه" }, { "en", "Monday" }, { "tr", "Pazartesi" }, { "ar", "الاثنين" } } },
                { "Tuesday", new Dictionary<string, string> { { "fa", "سه‌شنبه" }, { "en", "Tuesday" }, { "tr", "Salı" }, { "ar", "الثلاثاء" } } },
                { "Wednesday", new Dictionary<string, string> { { "fa", "چهارشنبه" }, { "en", "Wednesday" }, { "tr", "Çarşamba" }, { "ar", "الأربعاء" } } },
                { "Thursday", new Dictionary<string, string> { { "fa", "پنج‌شنبه" }, { "en", "Thursday" }, { "tr", "Perşembe" }, { "ar", "الخميس" } } },
                { "Friday", new Dictionary<string, string> { { "fa", "جمعه" }, { "en", "Friday" }, { "tr", "Cuma" }, { "ar", "الجمعة" } } },
                // مودال حذف پرسنل و مدیران
                { "DeleteTitle", new Dictionary<string, string> { { "fa", "⚠️ تاییدیه حذف قطعی پرونده پرسنلی" }, { "en", "⚠️ Confirm Permanent File Deletion" }, { "tr", "⚠️ Kalıcı Dosya Silme Onayı" }, { "ar", "⚠️ تأكيد الحذف النهائي لملف الموظف" } } },
                { "DeleteMsg", new Dictionary<string, string> { { "fa", "آیا از حذف کامل پرونده پرسنلی کارمند مطمئن هستید؟" }, { "en", "Are you sure you want to permanently delete this employee's file?" }, { "tr", "Bu personelin dosyasını kalıcı olarak silmek istediğinizden emin misiniz?" }, { "ar", "هل أنت متأكد من الحذف الكامل لملف هذا الموظف؟" } } },
                { "DeleteMsgAdmin", new Dictionary<string, string> { { "fa", "آیا از حذف ادمین مطمئن هستید؟" }, { "en", "Are you sure about removing the admin?" }, { "tr", "Yöneticiyi silmek istediğinizden emin misiniz?" }, { "ar", "هل أنت متأكد من حذف هذا المدير؟" } } },
                { "DeleteSubMsg", new Dictionary<string, string> { { "fa", "توجه: کلیه سوابق تردد این کارمند فوراً و به صورت غیرقابل بازگشت پاک خواهد شد." }, { "en", "Note: All attendance history will be permanently deleted and cannot be recovered." }, { "tr", "Not: Tüm giriş-çıkış geçmişi kalıcı olarak silinecek ve geri alınamayacaktır." }, { "ar", "تنبيه: سيتم مسح جميع سجلات حضور هذا الموظف فوراً وبشكل نهائي." } } },
                { "DeleteConfirmBtn", new Dictionary<string, string> { { "fa", "بله، حذف شود" }, { "en", "Yes, Delete" }, { "tr", "Evet, Silinsin" }, { "ar", "نعم، احذف" } } },
                { "kancelBtn", new Dictionary<string, string> { { "fa", "انصراف" }, { "en", "Cancel" }, { "tr", "İptal" }, { "ar", "إلغاء" } } },
                { "DeleteSelectedItem", new Dictionary<string, string> { { "fa", "آیتم انتخابی:" }, { "en", "Selected Item:" }, { "tr", "Seçilen Öğe:" }, { "ar", "العنصر المحدد:" } } },
                { "PCal_AdminDelete_Title", new Dictionary<string, string> { { "fa", "تاییدیه حذف قطعی اطلاعات مدیر سیستم" }, { "en", "Confirmation of Permanent System Admin Deletion" }, { "tr", "Sistem Yöneticisi Bilgilerinin Kalıcı Olarak Silinmesi Onayı" }, { "ar", "تأكيد الحذف النهائي لبيانات مدير النظام" } } },
                { "PCal_AdminDelete_DefaultTargetName", new Dictionary<string, string> { { "fa", "مدیر انتخاب شده" }, { "en", "Selected Admin" }, { "tr", "Seçilen Yönetici" }, { "ar", "المدير المحدد" } } },
                { "PCal_AdminDelete_SubMessage", new Dictionary<string, string> { { "fa", "توجه: با تایید نهایی حذف، کلیه دسترسی‌ها، مجوزها و سشن‌های فعال این ادمین فوراً ابطال و پاک خواهد شد." }, { "en", "Note: Upon final deletion approval, all access rights, permissions, and active sessions of this admin will be immediately revoked and wiped." }, { "tr", "Not: Nihai silme onayı ile birlikte, bu yöneticinin tüm erişim hakları, izinleri ve aktif oturumları derhal iptal edilecek ve silinecektir." }, { "ar", "تنبيه: بتأكيد الحذف النهائي، سيتم إلغاء جميع الصلاحيات والجلسات النشطة لهذا المدير فوراً." } } },
                                // دکمه‌های عملیاتی تردد سریع جدول ریشه صفحه
                { "BtnClockIn", new Dictionary<string, string> { { "fa", "ثبت ورود" }, { "en", "Clock In" }, { "tr", "Giriş" }, { "ar", "تسجيل دخول" } } },
                { "BtnClockOut", new Dictionary<string, string> { { "fa", "ثبت خروج" }, { "en", "Clock Out" }, { "tr", "Çıkış" }, { "ar", "تسجيل خروج" } } },
                { "BtnReportView", new Dictionary<string, string> { { "fa", "کارنامه" }, { "en", "Record" }, { "tr", "İş geçmişi" }, { "ar", "السجل" } } },
                { "TitleTAble", new Dictionary<string, string> { { "fa", "مدیریت پرسنل" }, { "en", "Personnel Management" }, { "tr", "Personel yönetimi" }, { "ar", "إدارة الموظفين" } } },
                { "SearchBar", new Dictionary<string, string> { { "fa", "نام یا کد ملی..." }, { "en", "Name or National ID..." }, { "tr", "İsim veya Kimlik No..." }, { "ar", "الاسم أو الرقم الوطني..." } } },
                { "Search", new Dictionary<string, string> { { "fa", "جستجو" }, { "en", "Search" }, { "tr", "Aramak" }, { "ar", "بحث" } } },
                { "session", new Dictionary<string, string> { { "fa", "سشن منقضی شده است..." }, { "en", "Your session has expired or you do not have access. Redirecting to the login page..." }, { "tr", "Oturumunuzun süresi doldu veya erişiminiz yok. Giriş sayfasına yönlendiriliyorsunuz..." }, { "ar", "انتهت صلاحية الجلسة أو ليس لديك صلاحية الوصول..." } } },

                // اعلان‌های صفحه مدیریت مدیران و سطوح دسترسی (ManageAdmins)
                { "PCal_ManageAdmins_AddSuccess", new Dictionary<string, string> { { "fa", "حساب کاربری مدیر جدید با نام {0} با موفقیت در سرور تعریف و ثبت گردید." }, { "en", "New system admin account {0} has been successfully registered." }, { "tr", "{0} adlı yeni sistem yöneticisi hesabı başarıyla oluşturuldu." }, { "ar", "تم إنشاء وتسجيل حساب المدير الجديد {0} في الخادم بنجاح." } } },
                { "PCal_ManageAdmins_EditSuccess", new Dictionary<string, string> { { "fa", "مشخصات و مجوزهای حساب کاربری مدیر با نام {0} با موفقیت اصلاح شد." }, { "en", "Permissions and details for admin {0} have been updated." }, { "tr", "{0} adlı yöneticinin bilgileri ve yetkileri güncellendi." }, { "ar", "تم تعديل بيانات وصلاحيات المدير {0} بنجاح." } } },
                { "PCal_ManageAdmins_FreezeSuccess", new Dictionary<string, string> { { "fa", "حساب کاربری مدیر با نام {0} مسدود (فریز) شد و سشن‌های او ابطال گردید." }, { "en", "Admin account {0} has been frozen and active sessions revoked." }, { "tr", "{0} adlı yönetici hesabı donduruldu ve aktif oturumları iptal edildi." }, { "ar", "تم تجميد حساب المدير {0} وإلغاء جلساته النشطة." } } },
                { "PCal_ManageAdmins_UnfreezeSuccess", new Dictionary<string, string> { { "fa", "حساب کاربری مدیر با نام {0} با موفقیت فعال و رفع مسدودیت شد." }, { "en", "Admin account {0} has been unfrozen and reactivated." }, { "tr", "{0} adlı yönetici hesabının engeli kaldırıldı ve aktifleştirildi." }, { "ar", "تم تفعيل حساب المدير {0} وإلغاء التجميد بنجاح." } } },
                { "PCal_ManageAdmins_RevokeTokenSuccess", new Dictionary<string, string> { { "fa", "توکن زنده عملیاتی مدیر با نام {0} ابطال شد و کاربر فوراً از برنامه خارج گردید." }, { "en", "Active operational token for admin {0} was revoked." }, { "tr", "{0} adlı yöneticinin aktif oturum anahtarı iptal edildi." }, { "ar", "تم إلغاء رمز الجلسة النشط للمدير {0} وتسجيل خروجه فوراً." } } },
                { "PCal_ManageAdmins_DeleteSuccess", new Dictionary<string, string> { { "fa", "حساب کاربری مدیر با نام {0} به همراه کلیه سوابق و مجوزهای او با موفقیت حذف گردید." }, { "en", "Admin account {0} and all associated permissions were permanently deleted." }, { "tr", "{0} adlı yönetici hesabı ve tüm yetkileri kalıcı olarak silindi." }, { "ar", "تم حذف حساب المدير {0} وجميع صلاحياته نهائياً." } } },
                { "PCal_ManageAdmins_LastSuperAdminError", new Dictionary<string, string> { { "fa", "خطا: سیستم باید حداقل دارای یک سوپر ادمین باشد. امکان حذف رتبه تنها سوپر ادمین ({0}) وجود ندارد!" }, { "en", "Error: The system must have at least one Super Admin. Cannot demote the only Super Admin ({0})!" }, { "tr", "Hata: Sistemde en az bir Süper Yönetici bulunmalıdır. Tek Süper Yöneticinin ({0}) yetkisi kaldırılamaz!" }, { "ar", "خطأ: يجب أن يحتوي النظام على مدير عام واحد على الأقل. لا يمكن إلغاء رتبة المدير العام الوحيد ({0})!" } } },
                { "PCal_AdminModal_NoRecordsFound", new Dictionary<string, string> { { "fa", "هیچ رکوردی در جدول مدیران سرور وجود ندارد." }, { "en", "No records found in the server admins table." }, { "tr", "Sunucu yöneticileri tablosunda hiçbir kayıt bulunamadı." }, { "ar", "لا توجد أي سجلات في جدول مدراء الخادم." } } },
                { "PCal_AdminModal_AccessDeniedError", new Dictionary<string, string> { { "fa", "🛑 خطای دسترسی: حساب کاربری شما فاقد مجوزهای ارشد جهت مدیریت سطوح دسترسی مدیران است!" }, { "en", "🛑 Access Denied: Your account lacks senior permissions to manage admin access levels!" }, { "tr", "🛑 Erişim Reddedildi: Hesabınız, yönetici erişim seviyelerini yönetmek için kıdemli izinlere sahip değil!" }, { "ar", "🛑 خطأ في الوصول: حسابك يفتقر إلى الصلاحيات العليا لإدارة مستويات وصول المدراء!" } } },
                { "PCal_System_AutoLogoutSuccess", new Dictionary<string, string> { { "fa", "خروج خودکار سیستم برای کارمند {0} در ساعت {1} ثبت شد." }, { "en", "System automatic clock-out recorded for {0} at {1}." }, { "tr", "{0} adlı personel için saat {1} itibarıyla sistem otomatik çıkışı kaydedildi." }, { "ar", "تم تسجيل الخروج التلقائي من النظام للموظف {0} في الساعة {1}." } } },
                { "PCal_ManageAdmins_LastSuperAdminErr", new Dictionary<string, string> { { "fa", "❌ خطا: سیستم باید حداقل دارای یک سوپر ادمین باشد. امکان حذف رتبه تنها سوپر ادمین وجود ندارد!" }, { "en", "❌ Error: The system must have at least one Super Admin. Cannot demote the only Super Admin!" }, { "tr", "❌ Hata: Sistemde en az bir Süper Admin bulunmalıdır. Tek Süper Admin yetkisi kaldırılamaz!" }, { "ar", "❌ خطأ: يجب أن يحتوي النظام على مدير عام واحد على الأقل. لا يمكن إزالة صلاحية المدير العام الوحيد!" } } },
                { "PCal_ManageAdmins_SaveSuccess", new Dictionary<string, string> { { "fa", "✅ تغییرات با موفقیت ذخیره شد." }, { "en", "✅ Changes saved successfully." }, { "tr", "✅ Değişiklikler başarıyla kaydedildi." }, { "ar", "✅ تم حفظ التغييرات بنجاح." } } },
                // واژگان صفحه مدیریت سطوح دسترسی و مدیران
                { "AccessPageTitle", new Dictionary<string, string> { { "fa", "مدیریت سطوح دسترسی و مدیران" }, { "en", "Access Levels & Admins Management" }, { "tr", "Yetkilendirme Seviyeleri & Yönetici Yönetimi" }, { "ar", "إدارة مستويات الوصول والمدراء" } } },
                { "NewAdminBtn", new Dictionary<string, string> { { "fa", "➕ مدیر جدید" }, { "en", "➕ New Admin" }, { "tr", "➕ Yeni Yönetici" }, { "ar", "➕ مدير جديد" } } },
                { "SearchAdminPlaceholder", new Dictionary<string, string> { { "fa", "جستجوی نام کاربری..." }, { "en", "Search username..." }, { "tr", "Kullanıcı adı ara..." }, { "ar", "البحث عن اسم المستخدم..." } } },
                { "ThAdminUsername", new Dictionary<string, string> { { "fa", "نام کاربری مدیر" }, { "en", "Admin Username" }, { "tr", "Yönetici Kullanıcı Adı" }, { "ar", "اسم مستخدم المدير" } } },
                { "ThAccessType", new Dictionary<string, string> { { "fa", "نوع دسترسی" }, { "en", "Access Type" }, { "tr", "Yetki Türü" }, { "ar", "نوع الصلاحية" } } },
                { "ThAccountStatus", new Dictionary<string, string> { { "fa", "وضعیت حساب" }, { "en", "Account Status" }, { "tr", "Hesap Durumu" }, { "ar", "حالة الحساب" } } },
                { "ThActiveToken", new Dictionary<string, string> { { "fa", "توکن زنده عملیاتی" }, { "en", "Active Operational Token" }, { "tr", "Aktif Operasyonel Token" }, { "ar", "رمز الجلسة النشط" } } },
                { "ThTokenExpiration", new Dictionary<string, string> { { "fa", "انقضای توکن" }, { "en", "Token Expiration" }, { "tr", "Token Süresi" }, { "ar", "انتهاء الصلاحية" } } },
                { "ThSessionStatus", new Dictionary<string, string> { { "fa", "وضعیت سشن" }, { "en", "Session Status" }, { "tr", "Oturum Durumu" }, { "ar", "حالة الجلسة" } } },
                { "ThAdminActions", new Dictionary<string, string> { { "fa", "عملیات پرونده" }, { "en", "Actions" }, { "tr", "İşlemler" }, { "ar", "الإجراءات" } } },
                { "MenuBBtn", new Dictionary<string, string> { { "fa", "عملیات" }, { "en", "Operations" }, { "tr", "Operasyon" }, { "ar", "العمليات" } } },
                { "RoleSuperAdmin", new Dictionary<string, string> { { "fa", "سوپر ادمین" }, { "en", "Super Admin" }, { "tr", "Süper Yönetici" }, { "ar", "مدير عام" } } },
                { "RoleLimitedAdmin", new Dictionary<string, string> { { "fa", "مدیر محدود" }, { "en", "Limited Admin" }, { "tr", "Kısıtlı Yönetici" }, { "ar", "مدير محدود" } } },
                { "StatusActive", new Dictionary<string, string> { { "fa", "فعال" }, { "en", "Active" }, { "tr", "Aktif" }, { "ar", "نشط" } } },
                { "StatusInactive", new Dictionary<string, string> { { "fa", "غیرفعال" }, { "en", "Inactive" }, { "tr", "Pasif" }, { "ar", "غير نشط" } } },
                { "BtnLogoutRevoke", new Dictionary<string, string> { { "fa", "خروج و ابطال" }, { "en", "Logout & Revoke" }, { "tr", "Çıkış Yap & İptal Et" }, { "ar", "خروج وإلغاء" } } },
                { "TokenRevoked", new Dictionary<string, string> { { "fa", "ابطال شده" }, { "en", "Revoked" }, { "tr", "İptal Edildi" }, { "ar", "ملغى" } } },
                { "NoSession", new Dictionary<string, string> { { "fa", "فاقد سشن" }, { "en", "No Session" }, { "tr", "Oturum Yok" }, { "ar", "بدون جلسة" } } },
                { "SessionOnline", new Dictionary<string, string> { { "fa", "آنلاین" }, { "en", "Online" }, { "tr", "Çevrimiçi" }, { "ar", "متصل" } } },
                { "SearchBBtn", new Dictionary<string, string> { { "fa", "جستجو" }, { "en", "Search" }, { "tr", "Aramak" }, { "ar", "بحث" } } },
                { "EditBBtn", new Dictionary<string, string> { { "fa", "ویرایش" }, { "en", "Edit" }, { "tr", "düzenle" }, { "ar", "تعديل" } } },
                { "DeleteBBtn", new Dictionary<string, string> { { "fa", "حذف" }, { "en", "Delete" }, { "tr", "Silmek" }, { "ar", "حذف" } } },

                // مودال افزودن و ویرایش مدیران
                { "PCal_AdminModal_EditTitle", new Dictionary<string, string> { { "fa", "✏️ ویرایش کامل مشخصات و مجوزهای مدیر" }, { "en", "✏️ Edit Admin Permissions & Details" }, { "tr", "✏️ Yönetici İzinlerini ve Bilgilerini Düzenle" }, { "ar", "✏️ تعديل بيانات وصلاحيات المدير" } } },
                { "PCal_AdminModal_AddTitle", new Dictionary<string, string> { { "fa", "➕ ثبت و تعریف مدیر سیستم جدید" }, { "en", "➕ Register New System Admin" }, { "tr", "➕ Yeni Sistem Yöneticisi Tanımla" }, { "ar", "➕ تسجيل مدير نظام جديد" } } },
                { "PCal_AdminModal_UsernameLabel", new Dictionary<string, string> { { "fa", "نام کاربری ادمین:" }, { "en", "Admin Username:" }, { "tr", "Yönetici Kullanıcı Adı:" }, { "ar", "اسم مستخدم المدير:" } } },
                { "PCal_AdminModal_PasswordLabel", new Dictionary<string, string> { { "fa", "رمز عبور ادمین" }, { "en", "Admin Password" }, { "tr", "Yönetici Şifresi" }, { "ar", "كلمة مرور المدير" } } },
                { "PCal_AdminModal_PasswordHint", new Dictionary<string, string> { { "fa", "(جهت حفظ قبلی خالی بگذارید):" }, { "en", "(leave blank to keep current):" }, { "tr", "(mevcut olanı korumak için boş bırakın):" }, { "ar", "(اتركه فارغاً للإبقاء على الحالية):" } } },
                { "PCal_AdminModal_SuperAdminLabel", new Dictionary<string, string> { { "fa", "👑 اعطای دسترسی سوپر ادمین (مدیریت مدیران)" }, { "en", "👑 Grant Super Admin Privileges (Manage Admins)" }, { "tr", "👑 Süper Yönetici Yetkileri Ver (Yöneticileri Yönet)" }, { "ar", "👑 منح صلاحيات المدير العام (إدارة المدراء)" } } },
                { "PCal_AdminModal_PermissionsSectionTitle", new Dictionary<string, string> { { "fa", "📌 تعیین سطوح دسترسی پرسنلی:" }, { "en", "📌 Determine Personnel Access Levels:" }, { "tr", "📌 Personel Erişim Seviyelerini Belirle:" }, { "ar", "📌 تحديد صلاحيات إدارة الموظفين:" } } },
                { "PCal_AdminModal_CanAddLabel", new Dictionary<string, string> { { "fa", "توانایی افزودن پرسنل جدید" }, { "en", "Ability to add new personnel" }, { "tr", "Yeni personel ekleme yetkisi" }, { "ar", "إمكانية إضافة موظفين جدد" } } },
                { "PCal_AdminModal_CanEditLabel", new Dictionary<string, string> { { "fa", "توانایی ویرایش مشخصات و تردد پرسنل" }, { "en", "Ability to edit personnel details & traffic" }, { "tr", "Personel bilgilerini ve trafiğini düzenleme yetkisi" }, { "ar", "إمكانية تعديل بيانات وحضور الموظفين" } } },
                { "PCal_AdminModal_CanDeleteLabel", new Dictionary<string, string> { { "fa", "توانایی حذف کامل پرسنل و رکوردها" }, { "en", "Ability to completely delete personnel & records" }, { "tr", "Personel ve kayıtları tamamen silme yetkisi" }, { "ar", "إمكانية الحذف الكامل للموظفين والسجلات" } } },
                { "PCal_AdminModal_SaveBtn", new Dictionary<string, string> { { "fa", "💾 ذخیره اطلاعات مدیر" }, { "en", "💾 Save Admin Information" }, { "tr", "💾 Yönetici Bilgilerini Kaydet" }, { "ar", "💾 حفظ بيانات المدير" } } },
                { "PCal_AdminModal_CancelBtn", new Dictionary<string, string> { { "fa", "انصراف" }, { "en", "Cancel" }, { "tr", "İptal" }, { "ar", "إلغاء" } } },
                               { "PCal_AdminModal_ImageFormatError", new Dictionary<string, string> { { "fa", "فرمت فایل انتخاب‌شده مجاز نیست! لطفاً فقط تصویر (JPG, PNG, WEBP) انتخاب کنید." }, { "en", "Invalid file format! Please select an image file only (JPG, PNG, WEBP)." }, { "tr", "Geçersiz dosya formatı! Lütfen yalnızca resim dosyası (JPG, PNG, WEBP) seçin." }, { "ar", "صيغة الملف غير مسموح بها! يرجى اختيار صورة فقط (JPG, PNG, WEBP)." } } },
                // کلیدهای مدیریت چندشعبه‌ای (دسته اصلی) و اپراتور فقط کیوسک
                { "PCal_AdminModal_BranchLabel", new Dictionary<string, string> { { "fa", "دسته اصلی / شعبه تحت مدیریت:" }, { "en", "Assigned Main Branch:" }, { "tr", "Atanan Ana Şube:" }, { "ar", "الفرع الرئيسي المخصص:" } } },
                { "PCal_AdminModal_AllBranchesOption", new Dictionary<string, string> { { "fa", "👑 دسترسی کل به تمام دسته‌های اصلی (سوپر ادمین ریشه)" }, { "en", "👑 Full Access to All Main Branches (Root SuperAdmin)" }, { "tr", "👑 Tüm Ana Şubelere Tam Erişim (Kök Süper Yönetici)" }, { "ar", "👑 صلاحية كاملة لجميع الفروع الرئيسية" } } },
                { "PCal_AdminModal_KioskOnlyBadge", new Dictionary<string, string> { { "fa", "اپراتور فقط کیوسک" }, { "en", "Kiosk-Only Operator" }, { "tr", "Sadece Kiosk Operatörü" }, { "ar", "مشغل جهاز الحضور فقط" } } },
                { "PCal_AdminModal_KioskOnlyHint", new Dictionary<string, string> { { "fa", "توجه: در صورت فعال نکردن هیچ مجوزی، این حساب فقط به صفحه کیوسک دسترسی خواهد داشت." }, { "en", "Note: If no permissions are checked, this account will only access the Kiosk screen." }, { "tr", "Not: Hiçbir yetki seçilmezse bu hesap yalnızca Kiosk ekranına erişebilir." }, { "ar", "ملاحظة: في حال عدم تحديد أي صلاحية، سيتاح لهذا الحساب الدخول إلى شاشة الحضور فقط." } } },
                { "PCal_Loc_CalendarTypeLabel", new Dictionary<string, string> { { "fa", "تقویم رسمی محاسبات و اسناد این دسته اصلی:" }, { "en", "Official Calendar for This Branch:" }, { "tr", "Bu Şubenin Resmi Takvimi:" }, { "ar", "التقويم الرسمي لهذا الفرع:" } } },

                // مودال‌های امنیتی و سیستم
                { "PCal_Security_LogoutTitle", new Dictionary<string, string> { { "fa", "🚪 تاییدیه خروج از سیستم" }, { "en", "🚪 Logout Confirmation" }, { "tr", "🚪 Sistemden Çıkış Onayı" }, { "ar", "🚪 تأكيد تسجيل الخروج" } } },
                { "PCal_Security_LogoutMsg", new Dictionary<string, string> { { "fa", "آیا برای خروج از پنل مدیریت سیستم مطمئن هستید؟" }, { "en", "Are you sure you want to log out of the system administration panel?" }, { "tr", "Sistem yönetim panelinden çıkış yapmak istediğinizden emin misiniz?" }, { "ar", "هل أنت متأكد من رغبتك في تسجيل الخروج من لوحة الإدارة؟" } } },
                { "PCal_Security_LogoutSubMsg", new Dictionary<string, string> { { "fa", "با خروج شما، سشن فعلی باطل شده و نیاز به ورود مجدد خواهید داشت." }, { "en", "Upon logging out, your current session will be invalidated, and you will need to log in again." }, { "tr", "Çıkış yaptığınızda mevcut oturumunuz sonlandırılacak ve tekrar giriş yapmanız gerekecektir." }, { "ar", "بتسجيل خروجك، سيتم إلغاء الجلسة الحالية وستحتاج إلى تسجيل الدخول مرة أخرى." } } },
                { "PCal_Security_LogoutConfirmBtn", new Dictionary<string, string> { { "fa", "بله، خارج می‌شوم" }, { "en", "Yes, Log Out" }, { "tr", "Evet, Çıkış Yapıyorum" }, { "ar", "نعم، تسجيل الخروج" } } },
                { "PCal_Security_CancelBtn", new Dictionary<string, string> { { "fa", "انصراف" }, { "en", "Cancel" }, { "tr", "İptal" }, { "ar", "إلغاء" } } },
                { "PCal_Security_AccessTitle", new Dictionary<string, string> { { "fa", "⚠️ خطای دسترسی سیستم" }, { "en", "⚠️ System Access Error" }, { "tr", "⚠️ Sistem Erişim Hatası" }, { "ar", "⚠️ خطأ في الوصول إلى النظام" } } },
                { "PCal_Security_AccessMsg", new Dictionary<string, string> { { "fa", "حساب کاربری شما فاقد مجوز ورود است!" }, { "en", "Your account lacks login permissions!" }, { "tr", "Hesabınızın giriş yetkisi bulunmuyor!" }, { "ar", "حسابك يفتقر إلى صلاحية الدخول!" } } },
                { "PCal_Security_AccessSubMsg", new Dictionary<string, string> { { "fa", "شما اجازه ورود به پنل مدیریت پرسنل را ندارید. جهت اعطای دسترسی‌های لازم، لطفاً با مدیر ارشد سیستم تماس حاصل فرمایید." }, { "en", "You are not allowed to enter the personnel management panel. Please contact the senior system administrator to grant the necessary permissions." }, { "tr", "Personel yönetim paneline giriş izniniz yoktur. Gerekli yetkilerin verilmesi için lütfen kıdemli sistem yöneticisi ile iletişime geçin." }, { "ar", "غير مسموح لك بالدخول إلى لوحة إدارة الموظفين. يرجى التواصل مع مدير النظام لمنحك الصلاحيات اللازمة." } } },
                { "PCal_Security_IUnderstandBtn", new Dictionary<string, string> { { "fa", "متوجه شدم" }, { "en", "I Understand" }, { "tr", "Anladım" }, { "ar", "فهمت" } } },
                { "PCal_Security_HijackTitle", new Dictionary<string, string> { { "fa", "⚠️ هشدار عدم سطح دسترسی" }, { "en", "⚠️ Access Level Warning" }, { "tr", "⚠️ Erişim Seviyesi Uyarısı" }, { "ar", "⚠️ تحذير مستوى الوصول" } } },
                { "PCal_Security_HijackMsg", new Dictionary<string, string> { { "fa", "دسترسی غیرمجاز از طریق تغییر لینک!" }, { "en", "Unauthorized access via URL modification!" }, { "tr", "Bağlantı değişikliği yoluyla yetkisiz erişim!" }, { "ar", "وصول غير مصرح به عبر تعديل الرابط!" } } },
                { "PCal_Security_HijackSubMsg", new Dictionary<string, string> { { "fa", "کاربر محترم، حساب شما مجوز ورود مستقیم به صفحه درخواستی را ندارد. سیستم به صورت خودکار شما را به مسیر مجاز بازگرداند." }, { "en", "Dear user, your account does not have permission to directly access the requested page. The system has automatically redirected you to an authorized path." }, { "tr", "Sayın kullanıcı, hesabınız talep edilen sayfaya doğrudan erişim iznine sahip değildir. Sistem sizi otomatik olarak yetkilendirilmiş yola yönlendirdi." }, { "ar", "عزيزي المستخدم، حسابك لا يملك صلاحية الوصول المباشر إلى الصفحة المطلوبة. قام النظام بإعادتك تلقائياً إلى المسار المصرح به." } } },
                { "PCal_Security_CloseMenuTitle", new Dictionary<string, string> { { "fa", "بستن منو" }, { "en", "Close Menu" }, { "tr", "Menüyü Kapat" }, { "ar", "إغلاق القائمة" } } },

                // صفحه اصلی کیوسک تردد
                { "PCal_MainHome_PageTitle", new Dictionary<string, string> { { "fa", "لیست پرسنل و ثبت تردد" }, { "en", "Personnel List & Attendance Log" }, { "tr", "Personel Listesi ve Giriş-Çıkış Kaydı" }, { "ar", "قائمة الموظفين وتسجيل الحضور" } } },
                { "PCal_MainHome_SearchPlaceholder", new Dictionary<string, string> { { "fa", "جستجوی نام یا کد..." }, { "en", "Search name or code..." }, { "tr", "İsim veya kod ara..." }, { "ar", "البحث بالاسم أو الرمز..." } } },
                { "PCal_MainHome_SearchBtnText", new Dictionary<string, string> { { "fa", "جستجو 🔍" }, { "en", "Search 🔍" }, { "tr", "Ara 🔍" }, { "ar", "بحث 🔍" } } },
                { "PCal_MainHome_ClearBtnTitle", new Dictionary<string, string> { { "fa", "پاک کردن" }, { "en", "Clear" }, { "tr", "Temizle" }, { "ar", "مسح" } } },
                { "PCal_MainHome_LockedTitle", new Dictionary<string, string> { { "fa", "🔒 سیستم ثبت تردد غیرفعال است" }, { "en", "🔒 Attendance System is Disabled" }, { "tr", "🔒 Giriş-Çıkış Sistemi Devre Dışı" }, { "ar", "🔒 نظام تسجيل الحضور معطل" } } },
                { "PCal_MainHome_LockedSub", new Dictionary<string, string> { { "fa", "این دستگاه مجاز به ثبت تردد نیست. لطفا از ادمین مجموعه بخواهید ابتدا سیستم را فعال کند." }, { "en", "This device is not authorized for attendance tracking. Please ask the administrator to activate the system." }, { "tr", "Bu cihaz giriş-çıkış kaydı için yetkilendirilmemiştir. Lütfen yöneticiden sistemi aktif etmesini isteyin." }, { "ar", "هذا الجهاز غير مصرح له بتسجيل الحضور. يرجى الطلب من المدير تفعيل النظام أولاً." } } },
                { "PCal_MainHome_AdminLoginBtn", new Dictionary<string, string> { { "fa", "🔑 ورود ادمین" }, { "en", "🔑 Admin Login" }, { "tr", "🔑 Yönetici Girişi" }, { "ar", "🔑 دخول المدير" } } },
                { "PCal_MainHome_ThAvatar", new Dictionary<string, string> { { "fa", "عکس" }, { "en", "Photo" }, { "tr", "Fotoğraf" }, { "ar", "الصورة" } } },
                { "PCal_MainHome_ThName", new Dictionary<string, string> { { "fa", "نام کارمند" }, { "en", "Employee Name" }, { "tr", "Personel Adı" }, { "ar", "اسم الموظف" } } },
                { "PCal_MainHome_ThStatus", new Dictionary<string, string> { { "fa", "وضعیت فعلی" }, { "en", "Current Status" }, { "tr", "Mevcut Durum" }, { "ar", "الحالة الحالية" } } },
                { "PCal_MainHome_ThActions", new Dictionary<string, string> { { "fa", "عملیات تردد سریع" }, { "en", "Quick Action" }, { "tr", "Hızlı İşlem" }, { "ar", "تسجيل سريع" } } },
                { "PCal_MainHome_NoPersonnel", new Dictionary<string, string> { { "fa", "هیچ پرسنلی مطابق جستجو یافت نشد." }, { "en", "No personnel found matching the search." }, { "tr", "Aramaya uygun personel bulunamadı." }, { "ar", "لم يتم العثور على موظفين مطابقين للبحث." } } },
                { "PCal_MainHome_StatusAbsent", new Dictionary<string, string> { { "fa", "خارج / غایب" }, { "en", "Absent / Out" }, { "tr", "Dışarıda / Yok" }, { "ar", "خارج / غائب" } } },
                { "PCal_MainHome_StatusPresent", new Dictionary<string, string> { { "fa", "حاضر" }, { "en", "Present" }, { "tr", "İçeride / Mevcut" }, { "ar", "حاضر" } } },
                { "PCal_MainHome_BtnClockIn", new Dictionary<string, string> { { "fa", "ورود" }, { "en", "Clock In" }, { "tr", "Giriş" }, { "ar", "دخول" } } },
               { "PCal_MainHome_BtnClockOut", new Dictionary<string, string> { { "fa", "ثبت خروج" }, { "en", "Record Clock Out" }, { "tr", "Çıkış Kaydet" }, { "ar", "تسجيل الخروج" } } },
                { "PCal_MainHome_Notification", new Dictionary<string, string> { { "fa", "اطلاع‌رسانی" }, { "en", "Notification" }, { "tr", "Bildirim" }, { "ar", "إشعار" } } },
                { "PCal_MainHome_Now", new Dictionary<string, string> { { "fa", "اکنون" }, { "en", "Now" }, { "tr", "Şimdi" }, { "ar", "الآن" } } },
                { "PCal_MainHome_CloseBtn", new Dictionary<string, string> { { "fa", "بستن" }, { "en", "Close" }, { "tr", "Kapat" }, { "ar", "إغلاق" } } },
                { "PCal_MainHome_DefaultUser", new Dictionary<string, string> { { "fa", "کاربر" }, { "en", "User" }, { "tr", "Kullanıcı" }, { "ar", "مستخدم" } } },
                { "PCal_MainHome_ClockInSuccess", new Dictionary<string, string> { { "fa", "{0} ورود ثبت شد." }, { "en", "{0} checked in successfully." }, { "tr", "{0} giriş kaydı yapıldı." }, { "ar", "تم تسجيل دخول {0} بنجاح." } } },
                { "PCal_MainHome_ClockOutSuccess", new Dictionary<string, string> { { "fa", "{0} خروج ثبت شد." }, { "en", "{0} checked out successfully." }, { "tr", "{0} çıkış kaydı yapıldı." }, { "ar", "تم تسجيل خروج {0} بنجاح." } } },
                { "PCal_MainHome_LoadError", new Dictionary<string, string> { { "fa", "خطا در بارگذاری داده‌ها: {0}" }, { "en", "Error loading data: {0}" }, { "tr", "Veri yükleme hatası: {0}" }, { "ar", "خطأ في تحميل البيانات: {0}" } } },
                { "PCal_MainHome_ClockInError", new Dictionary<string, string> { { "fa", "خطا در ثبت ورود: {0}" }, { "en", "Error during clock-in: {0}" }, { "tr", "Giriş kaydı hatası: {0}" }, { "ar", "خطأ في تسجيل الدخول: {0}" } } },
                { "PCal_MainHome_ClockOutError", new Dictionary<string, string> { { "fa", "خطا در ثبت خروج: {0}" }, { "en", "Error during clock-out: {0}" }, { "tr", "Çıkış kaydı hatası: {0}" }, { "ar", "خطأ في تسجيل الخروج: {0}" } } },
                { "PCal_MainHome_KioskLocked", new Dictionary<string, string> { { "fa", "🔒 سیستم مدیریت خارج شد و کیوسک تردد قفل گردید." }, { "en", "🔒 Management system logged out and kiosk locked." }, { "tr", "🔒 Yönetim sisteminden çıkış yapıldı ve kiosk kilitlendi." }, { "ar", "🔒 تم تسجيل الخروج من الإدارة وقفل جهاز الحضور." } } },
                { "PCal_MainHome_SourceManual", new Dictionary<string, string> { { "fa", "ثبت دستی ادمین" }, { "en", "Manual Admin" }, { "tr", "Manuel Yönetici" }, { "ar", "تسجيل يدوي" } } },
                { "PCal_MainHome_SourceFast", new Dictionary<string, string> { { "fa", "سریع ادمین" }, { "en", "Fast Admin" }, { "tr", "Hızlı Yönetici" }, { "ar", "سريع من المدير" } } },
                { "PCal_MainHome_SourceKiosk", new Dictionary<string, string> { { "fa", "دستگاه کیوسک" }, { "en", "Kiosk Device" }, { "tr", "Kiosk Cihazı" }, { "ar", "جهاز البصمة" } } },
                { "PCal_MainHome_SourceAuto", new Dictionary<string, string> { { "fa", "خروج خودکار" }, { "en", "Auto Logout" }, { "tr", "Otomatik Çıkış" }, { "ar", "خروج تلقائي" } } },
                { "PCal_MainHome_AutoLabel", new Dictionary<string, string> { { "fa", "سیستم" }, { "en", "System" }, { "tr", "Sistem" }, { "ar", "النظام" } } },
                { "PCal_MainHome_AlreadyHasOpenRecord", new Dictionary<string, string> { { "fa", "شما یک تردد باز فعال در سیستم دارید. ابتدا باید خروج ثبت کنید." }, { "en", "You have an active open attendance record. You must clock out first." }, { "tr", "Sistemde aktif açık bir geçiş kaydınız var. Önce çıkış yapmalısınız." }, { "ar", "لديك سجل دخول مفتوح حالياً في النظام. يجب تسجيل الخروج أولاً." } } },

                // صفحه ورود ادمین سیستم
                { "PCal_Login_CardHeader", new Dictionary<string, string> { { "fa", "ورود به پنل مدیریت" }, { "en", "Admin Panel Login" }, { "tr", "Yönetici Paneli Girişi" }, { "ar", "تسجيل الدخول إلى لوحة الإدارة" } } },
                { "PCal_Login_UsernameLabel", new Dictionary<string, string> { { "fa", "نام کاربری ادمین:" }, { "en", "Admin Username:" }, { "tr", "Yönetici Kullanıcı Adı:" }, { "ar", "اسم مستخدم المدير:" } } },
                { "PCal_Login_PasswordLabel", new Dictionary<string, string> { { "fa", "رمز عبور:" }, { "en", "Password:" }, { "tr", "Şifre:" }, { "ar", "كلمة المرور:" } } },
                { "PCal_Login_SubmitBtn", new Dictionary<string, string> { { "fa", "ورود به سیستم" }, { "en", "Login to System" }, { "tr", "Sisteme Giriş Yap" }, { "ar", "دخول إلى النظام" } } },
                { "PCal_Login_RequiredFields", new Dictionary<string, string> { { "fa", "لطفا نام کاربری و رمز عبور را وارد نمایید." }, { "en", "Please enter your username and password." }, { "tr", "Lütfen kullanıcı adınızı ve şifrenizi giriniz." }, { "ar", "يرجى إدخال اسم المستخدم وكلمة المرور." } } },
                // پنل مدیریت پرسنل و کارنامه
                { "PCal_AdminPanel_ReportModalTitle", new Dictionary<string, string> { { "fa", "کارنامه تفکیکی و مدیریت ساعت کاری:" }, { "en", "Detailed Report & Work Hours Management:" }, { "tr", "Detaylı Karne ve Çalışma Saatleri Yönetimi:" }, { "ar", "سجل الدوام التفصيلي وإدارة ساعات العمل:" } } },
                { "PCal_AdminPanel_TotalHoursUnit", new Dictionary<string, string> { { "fa", "00:00 ساعت" }, { "en", "00:00 Hrs" }, { "tr", "00:00 Saat" }, { "ar", "00:00 ساعة" } } },
                { "PCal_AdminPanel_ImageUploadError", new Dictionary<string, string> { { "fa", "خطا در بارگذاری فایل تصویر: {0}" }, { "en", "Error uploading image file: {0}" }, { "tr", "Resim dosyası yüklenirken hata oluştu: {0}" }, { "ar", "خطأ في تحميل ملف الصورة: {0}" } } },
                { "PCal_AdminPanel_EmpNameRequired", new Dictionary<string, string> { { "fa", "خطا: وارد کردن نام و نام خانوادگی کارمند الزامی است!" }, { "en", "Error: Employee full name is required!" }, { "tr", "Hata: Personel adı ve soyadı zorunludur!" }, { "ar", "خطأ: إدخال الاسم الكامل للموظف إلزامي!" } } },
                { "PCal_AdminPanel_EmpCodeRequired", new Dictionary<string, string> { { "fa", "خطا: وارد کردن کد ملی / شناسایی کارمند الزامی است!" }, { "en", "Error: Employee national ID code is required!" }, { "tr", "Hata: Personel kimlik numarası zorunludur!" }, { "ar", "خطأ: إدخال الرقم الوطني / التعريفي للموظف إلزامي!" } } },
                { "PCal_AdminPanel_ErrNameLength", new Dictionary<string, string> { { "fa", "خطا: طول نام و نام خانوادگی نمی‌تواند بیشتر از ۴۰ کاراکتر باشد." }, { "en", "Error: Full name cannot exceed 40 characters." }, { "tr", "Hata: Ad ve soyad 40 karakteri geçemez." }, { "ar", "خطأ: لا يمكن أن يتجاوز الاسم الكامل ٤٠ حرفاً." } } },
                { "PCal_AdminPanel_ErrCodeLength", new Dictionary<string, string> { { "fa", "خطا: کد ملی باید حداقل ۱۰ رقم و حداکثر ۲۰ رقم باشد." }, { "en", "Error: National ID must be between 10 and 20 digits." }, { "tr", "Hata: Kimlik numarası en az 10, en fazla 20 haneli olmalıdır." }, { "ar", "خطأ: يجب أن يتكون الرقم الوطني من ١٠ إلى ٢٠ رقماً." } } },
                { "PCal_AdminPanel_ErrPhoneLength", new Dictionary<string, string> { { "fa", "خطا: شماره تماس نمی‌تواند بیشتر از ۱۵ رقم باشد." }, { "en", "Error: Phone number cannot exceed 15 digits." }, { "tr", "Hata: Telefon numarası 15 haneyi geçemez." }, { "ar", "خطأ: لا يمكن أن يتجاوز رقم الهاتف ١٥ رقماً." } } },
                { "PCal_AdminPanel_DuplicateCodeEdit", new Dictionary<string, string> { { "fa", "خطا: این کد ملی قبلاً برای کارمند دیگری در سیستم ثبت شده است! کد ملی باید منحصربه‌فرد باشد." }, { "en", "Error: This ID is already assigned to another employee! It must be unique." }, { "tr", "Hata: Bu kimlik numarası başka bir personele kayıtlı! Benzersiz olmalıdır." }, { "ar", "خطأ: هذا الرقم الوطني مسجل لموظف آخر في النظام! يجب أن يكون فريداً." } } },
                { "PCal_AdminPanel_DuplicateCodeAdd", new Dictionary<string, string> { { "fa", "خطا: کارمندی با این کد ملی قبلاً در سیستم تعریف شده است! ورود کد ملی تکراری مجاز نیست." }, { "en", "Error: An employee with this ID already exists! Duplicate ID is not allowed." }, { "tr", "Hata: Bu kimlik numarasına sahip bir personel zaten mevcut!" }, { "ar", "خطأ: يوجد موظف مسجل بهذا الرقم الوطني مسبقاً! لا يسمح بالتكرار." } } },
                { "PCal_AdminPanel_DelEmpTitle", new Dictionary<string, string> { { "fa", "تاییدیه حذف قطعی پرونده پرسنلی" }, { "en", "Confirm Permanent Employee Deletion" }, { "tr", "Personel Dosyası Kalıcı Silme Onayı" }, { "ar", "تأكيد الحذف النهائي لملف الموظف" } } },
                { "PCal_AdminPanel_DelEmpMsg", new Dictionary<string, string> { { "fa", "آیا از حذف کامل پرونده پرسنلی کارمند با نام «{0}» مطمئن هستید؟" }, { "en", "Are you sure you want to completely delete employee '{0}'?" }, { "tr", "'{0}' adlı personelin dosyasını tamamen silmek istediğinizden emin misiniz?" }, { "ar", "هل أنت متأكد من الحذف الكامل لملف الموظف «{0}»؟" } } },
                { "PCal_AdminPanel_DelEmpSubMsg", new Dictionary<string, string> { { "fa", "توجه: کلیه سوابق تردد این کارمند فوراً و به صورت غیرقابل بازگشت پاک خواهد شد." }, { "en", "Note: All attendance records for this employee will be permanently wiped." }, { "tr", "Not: Bu personelin tüm geçiş kayıtları kalıcı olarak silinecektir." }, { "ar", "تنبيه: سيتم مسح جميع سجلات حضور هذا الموظف فوراً وبشكل لا يمكن التراجع عنه." } } },
                { "PCal_AdminPanel_FastInError", new Dictionary<string, string> { { "fa", "خطا در ثبت ورود سریع: {0}" }, { "en", "Error during quick clock-in: {0}" }, { "tr", "Hızlı giriş kaydı hatası: {0}" }, { "ar", "خطأ في تسجيل الدخول السريع: {0}" } } },
                { "PCal_AdminPanel_FastOutError", new Dictionary<string, string> { { "fa", "خطا در ثبت خروج سریع: {0}" }, { "en", "Error during quick clock-out: {0}" }, { "tr", "Hızlı çıkış kaydı hatası: {0}" }, { "ar", "خطأ في تسجيل الخروج السريع: {0}" } } },
                { "PCal_AdminPanel_ManualDateMismatch", new Dictionary<string, string> { { "fa", "خطا: تاریخ خروج باید دقیقاً همان روز تاریخ ورود باشد!" }, { "en", "Error: Clock-out date must match the clock-in date!" }, { "tr", "Hata: Çıkış tarihi giriş tarihi ile aynı gün olmalıdır!" }, { "ar", "خطأ: يجب أن يطابق تاريخ الخروج نفس يوم تاريخ الدخول!" } } },
                { "PCal_AdminPanel_ManualTimeOrderError", new Dictionary<string, string> { { "fa", "خطا: ساعت خروج نمی‌تواند قبل‌تر از ساعت ورود تنظیم شود!" }, { "en", "Error: Clock-out time cannot be earlier than clock-in time!" }, { "tr", "Hata: Çıkış saati giriş saatinden önce olamaz!" }, { "ar", "خطأ: لا يمكن أن يكون وقت الخروج قبل وقت الدخول!" } } },
                { "PCal_AdminPanel_AuditEditReason", new Dictionary<string, string> { { "fa", "اصلاح ساعت کارکرد توسط ادمین در پنل کارنامه پرسنل" }, { "en", "Working hours adjusted by admin in report panel" }, { "tr", "Yönetici tarafından karne panelinde çalışma saatleri düzenlendi" }, { "ar", "تعديل ساعات العمل من قبل المدير في لوحة السجلات" } } },
                { "PCal_AdminPanel_InvalidTimeFormat", new Dictionary<string, string> { { "fa", "فرمت زمان وارد شده اشتباه است (مثال معتبر: 07:00 یا 17:30)" }, { "en", "Invalid time format (valid example: 07:00 or 17:30)" }, { "tr", "Geçersiz saat formatı (örnek: 07:00 veya 17:30)" }, { "ar", "صيغة الوقت المدخلة غير صحيحة (مثال صحيح: 07:00 أو 17:30)" } } },
                { "PCal_AdminPanel_ActiveAttendance", new Dictionary<string, string> { { "fa", "در حال تردد" }, { "en", "Active" }, { "tr", "Aktif Geçiş" }, { "ar", "حاضر حالياً" } } },
                { "PCal_AdminPanel_AllMonths", new Dictionary<string, string> { { "fa", "همه ماه‌های کارکرد" }, { "en", "All Working Months" }, { "tr", "Tüm Çalışma Ayları" }, { "ar", "جميع أشهر العمل" } } },
                { "PCal_AdminPanel_DelAttTitle", new Dictionary<string, string> { { "fa", "تاییدیه حذف قطعی رکورد تردد پرسنل" }, { "en", "Confirm Attendance Record Deletion" }, { "tr", "Geçiş Kaydı Silme Onayı" }, { "ar", "تأكيد الحذف النهائي لسجل الحضور" } } },
                { "PCal_AdminPanel_DelAttTargetName", new Dictionary<string, string> { { "fa", "تردد مورخ {0} ساعت {1}" }, { "en", "Attendance on {0} at {1}" }, { "tr", "{0} tarihli saat {1} geçişi" }, { "ar", "سجل بتاريخ {0} الساعة {1}" } } },
                { "PCal_AdminPanel_DelAttMsg", new Dictionary<string, string> { { "fa", "آیا از حذف کامل این رکورد تردد کاری پرسنل در تاریخ {0} مطمئن هستید؟" }, { "en", "Are you sure you want to delete this attendance record on {0}?" }, { "tr", "{0} tarihindeki bu çalışma geçiş kaydını silmek istediğinizden emin misiniz?" }, { "ar", "هل أنت متأكد من حذف سجل حضور الموظف بتاريخ {0}؟" } } },
                { "PCal_AdminPanel_DelAttSubMsg", new Dictionary<string, string> { { "fa", "توجه: با تایید نهایی، این ساعت ورود و خروج خاص به طور کامل پاک شده و در محاسبات این ماه لحاظ نخواهد شد." }, { "en", "Note: Once confirmed, this clock-in/out record will be deleted and excluded from monthly calculations." }, { "tr", "Not: Onaylandığında bu giriş-çıkış kaydı silinecek ve aylık hesaplamalara dahil edilmeyecektir." }, { "ar", "تنبيه: بتأكيد الحذف، سيتم مسح هذا السجل واستبعاده من حسابات هذا الشهر." } } },
                { "PCal_AdminPanel_DeleteError", new Dictionary<string, string> { { "fa", "خطا در حذف: {0}" }, { "en", "Error during deletion: {0}" }, { "tr", "Silme işlemi sırasında hata: {0}" }, { "ar", "خطأ أثناء الحذف: {0}" } } },
                { "PCal_AdminPanel_NoPermissionTitle", new Dictionary<string, string> { { "fa", "شما مجوز ندارید" }, { "en", "Permission denied" }, { "tr", "Yetkiniz yok" }, { "ar", "ليس لديك صلاحية" } } },
                { "PCal_AdminPanel_SessionExpired", new Dictionary<string, string> { { "fa", "سشن شما منقضی شده یا دسترسی ندارید. در حال انتقال به صفحه ورود..." }, { "en", "Your session has expired or access is denied. Redirecting to login..." }, { "tr", "Oturumunuz sona erdi veya erişiminiz yok. Giriş sayfasına yönlendiriliyorsunuz..." }, { "ar", "انتهت صلاحية الجلسة أو لا تملك صلاحية الوصول. جاري التحويل لصفحة الدخول..." } } },
                { "PCal_AdminPanel_NoEmployeesFound", new Dictionary<string, string> { { "fa", "هیچ رکوردی در جدول کارمندان وجود ندارد." }, { "en", "No records found in the employees table." }, { "tr", "Personel tablosunda kayıt bulunamadı." }, { "ar", "لا توجد أي سجلات في جدول الموظفين." } } },
                { "PCal_AdminPanel_SelectMonthLabel", new Dictionary<string, string> { { "fa", "انتخاب ماه کارکرد:" }, { "en", "Select Working Month:" }, { "tr", "Çalışma Ayını Seçin:" }, { "ar", "اختر شهر العمل:" } } },
                { "PCal_AdminPanel_RegularLabel", new Dictionary<string, string> { { "fa", "موظف:" }, { "en", "Regular:" }, { "tr", "Normal Mesai:" }, { "ar", "الدوام الرسمي:" } } },
                { "PCal_AdminPanel_OvertimeLabel", new Dictionary<string, string> { { "fa", "اضافه کار:" }, { "en", "Overtime:" }, { "tr", "Fazla Mesai:" }, { "ar", "العمل الإضافي:" } } },
                { "PCal_AdminPanel_AddManualBtn", new Dictionary<string, string> { { "fa", "ثبت تردد دستی جدید" }, { "en", "Add Manual Attendance" }, { "tr", "Yeni Manuel Geçiş Ekle" }, { "ar", "إضافة سجل حضور يدوي" } } },
                { "PCal_AdminPanel_ThDate", new Dictionary<string, string> { { "fa", "تاریخ روز" }, { "en", "Date" }, { "tr", "Tarih" }, { "ar", "التاريخ" } } },
                { "PCal_AdminPanel_ThTimeRange", new Dictionary<string, string> { { "fa", "ساعت تردد (ورود / خروج)" }, { "en", "Time (In / Out)" }, { "tr", "Geçiş Saati (Giriş / Çıkış)" }, { "ar", "وقت الحضور (دخول / خروج)" } } },
                { "PCal_AdminPanel_ThDuration", new Dictionary<string, string> { { "fa", "کارکرد" }, { "en", "Duration" }, { "tr", "Süre" }, { "ar", "المدة" } } },
                { "PCal_AdminPanel_ThTimeActions", new Dictionary<string, string> { { "fa", "عملیات ساعت کاری" }, { "en", "Time Actions" }, { "tr", "Saat İşlemleri" }, { "ar", "إجراءات الوقت" } } },
                { "PCal_AdminPanel_NoRecordsInRange", new Dictionary<string, string> { { "fa", "هیچ سابقه کارکردی برای بازه انتخابی وجود ندارد." }, { "en", "No attendance history found for the selected range." }, { "tr", "Seçilen aralık için çalışma geçmişi bulunamadı." }, { "ar", "لا يوجد سجل دوام للفترة المحددة." } } },
                { "PCal_AdminPanel_LabelClockIn", new Dictionary<string, string> { { "fa", "ورود:" }, { "en", "In:" }, { "tr", "Giriş:" }, { "ar", "دخول:" } } },
                { "PCal_AdminPanel_LabelClockOut", new Dictionary<string, string> { { "fa", "خروج:" }, { "en", "Out:" }, { "tr", "Çıkış:" }, { "ar", "خروج:" } } },
                { "PCal_AdminPanel_ActiveStatusDot", new Dictionary<string, string> { { "fa", "در حال تردد" }, { "en", "Active" }, { "tr", "Aktif" }, { "ar", "نشط" } } },
                { "PCal_AdminPanel_BtnStopFast", new Dictionary<string, string> { { "fa", "توقف تردد سریع" }, { "en", "Stop Tracking" }, { "tr", "Geçişi Durdur" }, { "ar", "إيقاف التتبع" } } },
                { "PCal_AdminPanel_BtnEditTime", new Dictionary<string, string> { { "fa", "ویرایش ساعت" }, { "en", "Edit Time" }, { "tr", "Saati Düzenle" }, { "ar", "تعديل الوقت" } } },
                { "PCal_AdminPanel_BtnDeleteTime", new Dictionary<string, string> { { "fa", "حذف" }, { "en", "Delete" }, { "tr", "Sil" }, { "ar", "حذف" } } },
                { "PCal_AdminPanel_SelectEmpPrompt", new Dictionary<string, string> { { "fa", "جهت مشاهده سوابق کارکرد، کارمند مورد نظر را انتخاب کنید." }, { "en", "Select an employee to view attendance history." }, { "tr", "Çalışma geçmişini görüntülemek için bir personel seçin." }, { "ar", "اختر موظفاً لعرض سجل الدوام." } } },
                { "PCal_AdminPanel_ManualModalEditTitle", new Dictionary<string, string> { { "fa", "ویرایش ردیف ساعت کاری" }, { "en", "Edit Working Hours" }, { "tr", "Çalışma Saatini Düzenle" }, { "ar", "تعديل سجل ساعات العمل" } } },
                { "PCal_AdminPanel_ManualModalAddTitle", new Dictionary<string, string> { { "fa", "ثبت دستی ساعت تردد جدید" }, { "en", "Add Manual Attendance Record" }, { "tr", "Yeni Manuel Geçiş Kaydı Ekle" }, { "ar", "تسجيل حضور يدوي جديد" } } },
                { "PCal_AdminPanel_ManualInDateLabel", new Dictionary<string, string> { { "fa", "تاریخ روز ورود:" }, { "en", "Clock-In Date:" }, { "tr", "Giriş Tarihi:" }, { "ar", "تاريخ الدخول:" } } },
                { "PCal_AdminPanel_ManualInTimeLabel", new Dictionary<string, string> { { "fa", "ساعت ورود:" }, { "en", "Clock-In Time:" }, { "tr", "Giriş Saati:" }, { "ar", "وقت الدخول:" } } },
                { "PCal_AdminPanel_ManualOutDateLabel", new Dictionary<string, string> { { "fa", "تاریخ روز خروج (قفل همگام با ورود):" }, { "en", "Clock-Out Date (Synced with Clock-In):" }, { "tr", "Çıkış Tarihi (Giriş ile Senkronize):" }, { "ar", "تاريخ الخروج (متزامن مع الدخول):" } } },
                { "PCal_AdminPanel_ManualOutTimeLabel", new Dictionary<string, string> { { "fa", "ساعت خروج:" }, { "en", "Clock-Out Time:" }, { "tr", "Çıkış Saati:" }, { "ar", "وقت الخروج:" } } },
                { "PCal_AdminPanel_ManualApplyChangesBtn", new Dictionary<string, string> { { "fa", "اعمال تغییرات" }, { "en", "Apply Changes" }, { "tr", "Değişiklikleri Uygula" }, { "ar", "تطبيق التغييرات" } } },
                { "PCal_AdminPanel_ManualSubmitBtn", new Dictionary<string, string> { { "fa", "ثبت ساعت تردد" }, { "en", "Save Attendance" }, { "tr", "Geçiş Saatini Kaydet" }, { "ar", "حفظ وقت الحضور" } } },
                { "PCal_AdminPanel_FullDaysLabel", new Dictionary<string, string> { { "fa", "تمام روز" }, { "en", "Full Days" }, { "tr", "Toplam Gün" }, { "ar", "إجمالي الأيام" } } },
                { "PCal_AdminPanel_TotalCombinedLabel", new Dictionary<string, string> { { "fa", "جمع کل" }, { "en", "Total" }, { "tr", "Toplam" }, { "ar", "المجموع" } } },
                { "PCal_Settings_MonthDaysStripHint", new Dictionary<string, string> { { "fa", "انتخاب سریع روزهای ماه با کلیک یا فلش‌ها:" }, { "en", "Quick toggle month days via click or arrows:" }, { "tr", "Ayın günlerini tıklayarak veya oklarla seçin:" }, { "ar", "تحديد أيام الشهر بسرعة بالنقر أو الأسهم:" } } },
                { "PCal_Settings_RegisteredHolidaysList", new Dictionary<string, string> { { "fa", "روزهای تعطیل خاص ثبت‌شده:" }, { "en", "Registered Special Holidays:" }, { "tr", "Kayıtlı Özel Tatiller:" }, { "ar", "أيام العطل الخاصة المسجلة:" } } },
                { "PCal_Settings_DoneHolidaysBtn", new Dictionary<string, string> { { "fa", "تایید و بازگشت به تنظیمات" }, { "en", "Done & Return" }, { "tr", "Tamam ve Dön" }, { "ar", "تأكيد والعودة" } } },
                { "PCal_Settings_SpecialHolidaysTitle", new Dictionary<string, string> { { "fa", "روزهای تعطیل خاص از تقویم (۱۰۰٪ اضافه کاری):" }, { "en", "Special Calendar Holidays (100% Overtime):" }, { "tr", "Özel Takvim Tatilleri (%100 Fazla Mesai):" }, { "ar", "أيام العطل الخاصة من التقويم (١٠٠٪ عمل إضافي):" } } },
                { "PCal_Settings_AddHolidayBtn", new Dictionary<string, string> { { "fa", "افزودن" }, { "en", "Add" }, { "tr", "Ekle" }, { "ar", "إضافة" } } },
                { "PCal_Settings_EnableOvertimeLabel", new Dictionary<string, string> { { "fa", "محاسبه اضافه کاری" }, { "en", "Calculate Overtime" }, { "tr", "Fazla Mesai Hesapla" }, { "ar", "احتساب العمل الإضافي" } } },
                { "PCal_Common_All", new Dictionary<string, string> { { "fa", "همه" }, { "en", "All" }, { "tr", "Tümü" }, { "ar", "الكل" } } },
                { "EmpFormAddTitle", new Dictionary<string, string> { { "fa", "کارمند جدید" }, { "en", "New Employee" }, { "tr", "Yeni Personel" }, { "ar", "موظف جديد" } } },
                { "EmpLabelName", new Dictionary<string, string> { { "fa", "نام و نام خانوادگی:" }, { "en", "Full Name:" }, { "tr", "Adı Soyadı:" }, { "ar", "الاسم الكامل:" } } },
                { "EmpLabelCode", new Dictionary<string, string> { { "fa", "کد ملی / شناسایی (حداقل ۱۰ رقم):" }, { "en", "National / ID Code (Min 10 Digits):" }, { "tr", "Kimlik / Personel No (En az 10 Haneli):" }, { "ar", "الرقم الوطني / التعريفي (١٠ أرقام على الأقل):" } } },
                { "EmpLabelPhone", new Dictionary<string, string> { { "fa", "شماره تماس:" }, { "en", "Phone Number:" }, { "tr", "Telefon Numarası:" }, { "ar", "رقم الهاتف:" } } },
                { "EmpLabelUpload", new Dictionary<string, string> { { "fa", "آپلود عکس" }, { "en", "Upload Photo" }, { "tr", "Fotoğraf Yükle" }, { "ar", "رفع الصورة" } } },
                { "EmpBtnSave", new Dictionary<string, string> { { "fa", "💾 ذخیره اطلاعات" }, { "en", "💾 Save Information" }, { "tr", "💾 Bilgileri Kaydet" }, { "ar", "💾 حفظ البيانات" } } },
                { "EmpBtnSaveChanges", new Dictionary<string, string> { { "fa", "💾 ثبت تغییرات" }, { "en", "Save Changes" }, { "tr", "💾 Değişiklikleri Kaydet" }, { "ar", "💾 حفظ التغييرات" } } },
                { "WorkSet", new Dictionary<string, string> { { "fa", "تنظیمات کاری" }, { "en", "Work Setting" }, { "tr", "Çalışma ayarları" }, { "ar", "إعدادات العمل" } } },
                { "PCal_AdminPanel_OvertimeAchievedTitle", new Dictionary<string, string> { { "fa", "دارای اضافه کاری محقق شده" }, { "en", "Achieved overtime" }, { "tr", "Gerçekleşen fazla mesai mevcut" }, { "ar", "يوجد عمل إضافي محقق" } } },
                { "PCal_AdminPanel_ActiveOvertimeTitle", new Dictionary<string, string> { { "fa", "حضور زنده در محدوده اضافه کاری" }, { "en", "Active presence in overtime zone" }, { "tr", "Fazla mesai aralığında aktif bulunma" }, { "ar", "تواجد نشط ضمن نطاق العمل الإضافي" } } },
                { "PCal_Emp_HideFromKioskLabel", new Dictionary<string, string> { { "fa", "عدم نمایش این پرسنل در صفحه کیوسک (مرخصی طولانی / غیبت)" }, { "en", "Hide this employee from Kiosk screen (Long leave / Absent)" }, { "tr", "Bu personeli Kiosk ekranında gizle (Uzun izin / Devamsızlık)" }, { "ar", "إخفاء هذا الموظف من شاشة الحضور (إجازة طويلة / غياب)" } } },
                { "PCal_Emp_BadgeHiddenKiosk", new Dictionary<string, string> { { "fa", "مخفی در کیوسک" }, { "en", "Hidden in Kiosk" }, { "tr", "Kiosk'ta Gizli" }, { "ar", "مخفي في الجهاز" } } },
                // تاریخچه و صفحه مدیریت اعلانات
                { "PCal_Toast_MinutesAgo", new Dictionary<string, string> { { "fa", "{0} دقیقه پیش" }, { "en", "{0} mins ago" }, { "tr", "{0} dakika önce" }, { "ar", "منذ {0} دقيقة" } } },
                { "PCal_Toast_HoursAgo", new Dictionary<string, string> { { "fa", "{0} ساعت پیش" }, { "en", "{0} hrs ago" }, { "tr", "{0} saat önce" }, { "ar", "منذ {0} ساعة" } } },
                { "PCal_AdminNotif_BtnTitle", new Dictionary<string, string> { { "fa", "اعلانات جاری سیستم" }, { "en", "System Live Notifications" }, { "tr", "Sistem Canlı Bildirimleri" }, { "ar", "إشعارات النظام المباشرة" } } },
                { "PCal_AdminNotif_ModalTitle", new Dictionary<string, string> { { "fa", "تاریخچه و اعلانات جاری عملیات مدیران و کیوسک" }, { "en", "Admins & Kiosk Live Operations Log" }, { "tr", "Yönetici ve Kiosk Canlı İşlem Bildirimleri" }, { "ar", "سجل وإشعارات عمليات المدراء وجهاز الحضور" } } },
                { "PCal_AdminNotif_ThAdmin", new Dictionary<string, string> { { "fa", "مدیر عامل / منبع" }, { "en", "Admin / Source" }, { "tr", "Yönetici / Kaynak" }, { "ar", "المدير / المصدر" } } },
                { "PCal_AdminNotif_ThEmployee", new Dictionary<string, string> { { "fa", "مشخصات پرسنل" }, { "en", "Employee Details" }, { "tr", "Personel Bilgileri" }, { "ar", "بيانات الموظف" } } },
                { "PCal_AdminNotif_ThMessage", new Dictionary<string, string> { { "fa", "شرح رویداد" }, { "en", "Event Description" }, { "tr", "Olay Açıklaması" }, { "ar", "وصف الحدث" } } },
                { "PCal_AdminNotif_ThTime", new Dictionary<string, string> { { "fa", "زمان ثبت" }, { "en", "Timestamp" }, { "tr", "Kayıt Zamanı" }, { "ar", "وقت التسجيل" } } },
                { "PCal_AdminNotif_NoLogs", new Dictionary<string, string> { { "fa", "هیچ اعلانی در سیستم ثبت نشده است." }, { "en", "No notifications recorded in the system." }, { "tr", "Sistemde kayıtlı bildirim bulunamadı." }, { "ar", "لا توجد أي إشعارات مسجلة في النظام." } } },
                { "PCal_AdminNotif_ClearAllBtn", new Dictionary<string, string> { { "fa", "پاکسازی تاریخچه اعلانات" }, { "en", "Clear Notification Logs" }, { "tr", "Bildirim Geçmişini Temizle" }, { "ar", "مسح سجل الإشعارات" } } },
                { "PCal_NotifCat_All", new Dictionary<string, string> { { "fa", "همه بخش‌ها" }, { "en", "All Sections" }, { "tr", "Tüm Bölümler" }, { "ar", "جميع الأقسام" } } },
                { "PCal_NotifCat_Kiosk", new Dictionary<string, string> { { "fa", "صفحه کیوسک" }, { "en", "Kiosk Screen" }, { "tr", "Kiosk Ekranı" }, { "ar", "شاشة الحضور" } } },
                { "PCal_NotifCat_AdminPanel", new Dictionary<string, string> { { "fa", "پنل پرسنل" }, { "en", "Personnel Panel" }, { "tr", "Personel Paneli" }, { "ar", "لوحة الموظفين" } } },
                { "PCal_NotifCat_ManageAdmins", new Dictionary<string, string> { { "fa", "مدیریت مدیران" }, { "en", "Manage Admins" }, { "tr", "Yönetici Yönetimi" }, { "ar", "إدارة المدراء" } } },
                { "PCal_Notif_RefreshBtn", new Dictionary<string, string> { { "fa", "بروزرسانی" }, { "en", "Refresh" }, { "tr", "Yenile" }, { "ar", "تحديث" } } },
                { "PCal_Notif_ResetFiltersBtn", new Dictionary<string, string> { { "fa", "پاکسازی فیلترها" }, { "en", "Reset Filters" }, { "tr", "Filtreleri Temizle" }, { "ar", "مسح الفلاتر" } } },
                { "PCal_Notif_SearchPlaceholder", new Dictionary<string, string> { { "fa", "نام کارمند، ادمین یا متن پیام..." }, { "en", "Employee, admin or message..." }, { "tr", "Personel, yönetici veya mesaj..." }, { "ar", "اسم الموظف، المدير أو نص الرسالة..." } } },
                { "PCal_Notif_FilterCategory", new Dictionary<string, string> { { "fa", "بخش (Category)" }, { "en", "Category" }, { "tr", "Bölüm (Category)" }, { "ar", "القسم (Category)" } } },
                { "PCal_Notif_FilterSubCategory", new Dictionary<string, string> { { "fa", "موضوع (SubCategory)" }, { "en", "SubCategory" }, { "tr", "Alt Konu" }, { "ar", "الموضوع (SubCategory)" } } },
                { "PCal_Notif_FilterType", new Dictionary<string, string> { { "fa", "وضعیت" }, { "en", "Type" }, { "tr", "Durum" }, { "ar", "الحالة" } } },
                { "PCal_Notif_FilterDate", new Dictionary<string, string> { { "fa", "تاریخ ثبت" }, { "en", "Created Date" }, { "tr", "Kayıt Tarihi" }, { "ar", "تاريخ التسجيل" } } },
                { "PCal_Notif_FilterTimeRange", new Dictionary<string, string> { { "fa", "بازه ساعتی" }, { "en", "Time Range" }, { "tr", "Saat Aralığı" }, { "ar", "النطاق الزمني" } } },
                { "PCal_Notif_ClearConfirmMsg", new Dictionary<string, string> { { "fa", "آیا از حذف کامل تمام سوابق و تاریخچه اعلانات سیستم مطمئن هستید؟" }, { "en", "Are you sure you want to permanently delete all notification logs?" }, { "tr", "Tüm sistem bildirim geçmişini kalıcı olarak silmek istediğinizden emin misiniz?" }, { "ar", "هل أنت متأكد من الحذف النهائي لجميع سجلات الإشعارات؟" } } },
                { "PCal_Notif_ClearConfirmSub", new Dictionary<string, string> { { "fa", "توجه: پس از پاکسازی، امکان بازیابی گزارش‌های ثبت‌شده وجود نخواهد داشت." }, { "en", "Note: Once cleared, recorded logs cannot be recovered." }, { "tr", "Not: Temizlendikten sonra kayıtlı günlükler geri getirilemez." }, { "ar", "تنبيه: بعد المسح، لا يمكن استعادة التقارير المسجلة." } } },
                // کلیدهای بخش‌بندی اعلانات جدید (خوانده‌نشده) و آرشیو اعلانات خوانده‌شده
                { "PCal_Notif_UnreadSectionTitle", new Dictionary<string, string> { { "fa", "اعلانات جدید و خوانده‌نشده" }, { "en", "New & Unread Notifications" }, { "tr", "Yeni ve Okunmamış Bildirimler" }, { "ar", "الإشعارات الجديدة وغير المقروءة" } } },
                { "PCal_Notif_ReadSectionTitle", new Dictionary<string, string> { { "fa", "آرشیو اعلانات خوانده‌شده" }, { "en", "Read Notifications Archive" }, { "tr", "Okunmuş Bildirimler Arşivi" }, { "ar", "أرشيف الإشعارات المقروءة" } } },
                { "PCal_Notif_MoveTop50Btn", new Dictionary<string, string> { { "fa", "انتقال ۵۰ اعلان جدید به خوانده‌شده‌ها" }, { "en", "Move Top 50 New to Read" }, { "tr", "İlk 50 Yeni Bildirimi Okundu Yap" }, { "ar", "نقل أحدث ٥٠ إشعاراً إلى المقروءة" } } },
                { "PCal_Notif_NoUnreadLogs", new Dictionary<string, string> { { "fa", "هیچ اعلان خوانده‌نشده‌ای وجود ندارد." }, { "en", "No unread notifications available." }, { "tr", "Okunmamış bildirim bulunmamaktadır." }, { "ar", "لا توجد إشعارات غير مقروءة." } } },
                // کلیدهای صفحه‌بندی جدول اعلانات جدید
                { "PCal_Notif_PrevPageBtn", new Dictionary<string, string> { { "fa", "قبلی" }, { "en", "Prev" }, { "tr", "Önceki" }, { "ar", "السابق" } } },
                { "PCal_Notif_NextPageBtn", new Dictionary<string, string> { { "fa", "بعدی" }, { "en", "Next" }, { "tr", "Sonraki" }, { "ar", "التالي" } } },
                { "PCal_Notif_PageLabel", new Dictionary<string, string> { { "fa", "صفحه" }, { "en", "Page" }, { "tr", "Sayfa" }, { "ar", "صفحة" } } },
                { "PCal_Notif_MonthlyManualSaved", new Dictionary<string, string> { { "fa", "کارکرد نهایی روز {0} برای پرسنل {1} به صورت دستی توسط {2} ثبت شد." }, { "en", "Final daily work on {0} for {1} was manually saved by {2}." }, { "tr", "{1} personelinin {0} tarihli kesin mesaisi {2} tarafından manuel kaydedildi." }, { "ar", "تم حفظ الدوام النهائي ليوم {0} للموظف {1} يدوياً بواسطة {2}." } } },
                { "PCal_Notif_MonthlyLeaveSaved", new Dictionary<string, string> { { "fa", "وضعیت {0} در تاریخ {1} برای پرسنل {2} توسط {3} ثبت گردید." }, { "en", "Status {0} on {1} for {2} was recorded by {3}." }, { "tr", "{2} personeli için {1} tarihinde {0} durumu {3} tarafından kaydedildi." }, { "ar", "تم تسجيل حالة {0} بتاريخ {1} للموظف {2} بواسطة {3}." } } },
                { "PCal_Notif_MonthlyReset", new Dictionary<string, string> { { "fa", "تنظیم دستی روز {0} برای پرسنل {1} توسط {2} به محاسبه خودکار بازگردانده شد." }, { "en", "Manual override on {0} for {1} was reset to automatic calculation by {2}." }, { "tr", "{1} personelinin {0} tarihli manuel ayarı {2} tarafından otomatik hesaplamaya döndürüldü." }, { "ar", "تمت إعادة التعديل اليدوي ليوم {0} للموظف {1} إلى الحساب التلقائي بواسطة {2}." } } },
                { "PCal_Notif_AttendanceMerged", new Dictionary<string, string> { { "fa", "تعداد {0} رکورد تردد پرسنل {1} در تاریخ {2} توسط {3} ادغام شد." }, { "en", "{0} attendance records for {1} on {2} were merged by {3}." }, { "tr", "{1} personelinin {2} tarihindeki {0} giriş/çıkış kaydı {3} tarafından birleştirildi." }, { "ar", "تم دمج {0} سجلات حضور للموظف {1} بتاريخ {2} بواسطة {3}." } } },

                // واحدهای زمانی ترکیبی برای برچسب زمان اعلان‌ها
                { "PCal_Time_DayUnit", new Dictionary<string, string> { { "fa", "روز" }, { "en", "days" }, { "tr", "gün" }, { "ar", "يوم" } } },
                { "PCal_Time_HourUnit", new Dictionary<string, string> { { "fa", "ساعت" }, { "en", "hrs" }, { "tr", "saat" }, { "ar", "ساعة" } } },
                { "PCal_Time_MinuteUnit", new Dictionary<string, string> { { "fa", "دقیقه" }, { "en", "mins" }, { "tr", "dakika" }, { "ar", "دقيقة" } } },
                { "PCal_Time_AgoSuffix", new Dictionary<string, string> { { "fa", "پیش" }, { "en", "ago" }, { "tr", "önce" }, { "ar", "منذ" } } },

                // اعلان‌های امنیتی نشست، توکن و کیوسک
                { "PCal_Kiosk_AdminOnlineLog", new Dictionary<string, string> { { "fa", "صفحه کیوسک تردد پرسنل با حساب مدیر {0} فعال و آنلاین شد." }, { "en", "Personnel attendance kiosk activated online under admin {0}." }, { "tr", "Personel geçiş kiosku {0} yöneticisi hesabıyla aktif edildi." }, { "ar", "تم تفعيل شاشة حضور الموظفين بحساب المدير {0}." } } },
                // اعلان‌های تغییر وضعیت نمایش در کیوسک و تنظیمات
                { "PCal_AdminPanel_EmpHiddenFromKioskLog", new Dictionary<string, string> { { "fa", "نمایش کارمند {0} در صفحه کیوسک توسط مدیر غیرفعال (مخفی) شد." }, { "en", "Employee {0} was hidden from the Kiosk screen by admin." }, { "tr", "{0} adlı personelin Kiosk ekranında görünürlüğü yönetici tarafından kapatıldı." }, { "ar", "تم إخفاء الموظف {0} من شاشة الحضور بواسطة المدير." } } },
                { "PCal_AdminPanel_EmpShownInKioskLog", new Dictionary<string, string> { { "fa", "نمایش کارمند {0} در صفحه کیوسک مجدداً توسط مدیر فعال شد." }, { "en", "Employee {0} visibility on the Kiosk screen was restored by admin." }, { "tr", "{0} adlı personelin Kiosk ekranında görünürlüğü yeniden açıldı." }, { "ar", "تمت إعادة إظهار الموظف {0} في شاشة الحضور بواسطة المدير." } } },
                { "PCal_AdminPanel_SettingsSavedSuccess", new Dictionary<string, string> { { "fa", "تنظیمات قوانین کاری و محاسبات سرور با موفقیت به‌روزرسانی و ذخیره شد." }, { "en", "Work rules and server calculation settings were updated and saved." }, { "tr", "Çalışma kuralları ve sunucu hesaplama ayarları güncellendi ve kaydedildi." }, { "ar", "تم تحديث وحفظ إعدادات قوانين العمل وحسابات الخادم بنجاح." } } },

                // اعلان‌های امنیتی نشست، ورود، خروج، انقضا و محدودسازی توکن
                { "PCal_Security_Log_AdminOnline", new Dictionary<string, string> { { "fa", "مدیر {0} با نشست فعال وارد برنامه شد و آنلاین گردید." }, { "en", "Admin {0} connected with an active session and is now online." }, { "tr", "Yönetici {0} aktif oturum ile bağlandı ve çevrimiçi oldu." }, { "ar", "اتصل المدير {0} بجلسة نشطة وأصبح متصلاً الآن." } } },
                { "PCal_Security_Log_LoginSuccess", new Dictionary<string, string> { { "fa", "مدیر {0} با موفقیت وارد پنل سیستم شد." }, { "en", "Admin {0} logged into the system panel." }, { "tr", "Yönetici {0} sistem paneline giriş yaptı." }, { "ar", "قام المدير {0} بتسجيل الدخول إلى لوحة النظام." } } },
                { "PCal_Security_Log_LoginFailed", new Dictionary<string, string> { { "fa", "تلاش ناموفق برای ورود به سیستم با نام کاربری {0} ثبت شد." }, { "en", "Failed login attempt recorded for username {0}." }, { "tr", "{0} kullanıcı adı ile başarısız giriş denemesi kaydedildi." }, { "ar", "تم تسجيل محاولة دخول فاشلة باسم المستخدم {0}." } } },
                { "PCal_Security_Log_LoginFrozenAttempt", new Dictionary<string, string> { { "fa", "تلاش ورود حساب مسدودشده {0} توسط سیستم مسدود گردید." }, { "en", "Login attempt by frozen account {0} was blocked." }, { "tr", "Dondurulmuş {0} hesabının giriş denemesi engellendi." }, { "ar", "تم حظر محاولة الدخول للحساب المجمد {0}." } } },
                { "PCal_Security_Log_LogoutSuccess", new Dictionary<string, string> { { "fa", "مدیر {0} از پنل مدیریت خارج شد و نشست او پایان یافت." }, { "en", "Admin {0} logged out and ended the session." }, { "tr", "Yönetici {0} panelden çıkış yaptı ve oturumu sonlandırdı." }, { "ar", "قام المدير {0} بتسجيل الخروج وإنهاء الجلسة." } } },
                { "PCal_Security_Log_TokenExpired", new Dictionary<string, string> { { "fa", "اعتبار زمانی توکن نشست مدیر {0} منقضی شد و دسترسی قطع گردید." }, { "en", "Session token for admin {0} expired and access was terminated." }, { "tr", "Yönetici {0} oturum anahtarının süresi doldu ve erişim kesildi." }, { "ar", "انتهت صلاحية رمز جلسة المدير {0} وتم قطع الوصول." } } },
                { "PCal_Security_Log_TokenRestricted", new Dictionary<string, string> { { "fa", "توکن نشست مدیر {0} به دلیل مسدودسازی یا ابطال محدود شد." }, { "en", "Session token for admin {0} was restricted due to freeze or revocation." }, { "tr", "Yönetici {0} oturum anahtarı dondurma veya iptal nedeniyle kısıtlandı." }, { "ar", "تم تقييد رمز جلسة المدير {0} بسبب التجميد أو الإلغاء." } } },

                // اعلان‌های جابه‌جایی و بازدید صفحات توسط مدیران
                { "PCal_Navigation_PageVisitLog", new Dictionary<string, string> { { "fa", "مدیر {0} وارد صفحه {1} شد." }, { "en", "Admin {0} navigated to {1}." }, { "tr", "Yönetici {0}, {1} sayfasına geçiş yaptı." }, { "ar", "انتقل المدير {0} إلى صفحة {1}." } } },
                { "PCal_System_AutoLogoutRetryScheduled", new Dictionary<string, string> { { "fa", "⚠️ خطا در خروج خودکار سیستم ({0}). عملیات تا ۵ دقیقه دیگر مجدداً تکرار خواهد شد." }, { "en", "⚠️ System auto-logout failed ({0}). The operation will retry once in 5 minutes." }, { "tr", "⚠️ Sistem otomatik çıkışı başarısız oldu ({0}). İşlem 5 dakika içinde bir kez daha tekrarlanacak." }, { "ar", "⚠️ فشل الخروج التلقائي للنظام ({0}). ستتم إعادة المحاولة مرة واحدة بعد ٥ دقائق." } } },
                { "PCal_System_AutoLogoutRetryFailed", new Dictionary<string, string> { { "fa", "❌ تلاش مجدد خروج خودکار سیستم نیز ناموفق بود ({0}). لطفاً وضعیت دیتابیس را بررسی نمایید." }, { "en", "❌ System auto-logout retry also failed ({0}). Please check the database status." }, { "tr", "❌ Sistem otomatik çıkış yeniden denemesi de başarısız oldu ({0}). Lütfen veritabanını kontrol edin." }, { "ar", "❌ فشلت إعادة محاولة الخروج التلقائي للنظام أيضاً ({0}). يرجى التحقق من قاعدة البيانات." } } },
                // اعلان خطاهای فنی و سیستمی بک‌اند
                { "PCal_System_BackendErrorLog", new Dictionary<string, string> { { "fa", "🚨 خطای سیستمی در بخش {0}: {1}" }, { "en", "🚨 System backend error in {0}: {1}" }, { "tr", "🚨 {0} bölümünde sistem sunucu hatası: {1}" }, { "ar", "🚨 خطأ تقني في النظام ضمن القسم {0}: {1}" } } },
                // پیام‌های بازخورد صفحه ورود ادمین
                { "PCal_Login_InvalidCredentials", new Dictionary<string, string> { { "fa", "❌ نام کاربری یا رمز عبور اشتباه است!" }, { "en", "❌ Invalid username or password!" }, { "tr", "❌ Kullanıcı adı veya şifre hatalı!" }, { "ar", "❌ اسم المستخدم أو كلمة المرور غير صحيحة!" } } },
                { "PCal_Login_AccountFrozen", new Dictionary<string, string> { { "fa", "❄️ حساب کاربری شما فریز شده است و اجازه ورود ندارید!" }, { "en", "❄️ Your account is frozen and login is denied!" }, { "tr", "❄️ Hesabınız dondurulmuştur ve giriş izniniz yoktur!" }, { "ar", "❄️ حسابك مجمد ولا يمكنك تسجيل الدخول!" } } },
                { "PCal_Login_SuccessFeedback", new Dictionary<string, string> { { "fa", "✅ ورود با موفقیت انجام شد." }, { "en", "✅ Login successful." }, { "tr", "✅ Giriş başarıyla tamamlandı." }, { "ar", "✅ تم تسجيل الدخول بنجاح." } } },
                { "PCal_Login_SystemError", new Dictionary<string, string> { { "fa", "❌ خطایی در فرآیند ورود رخ داد!" }, { "en", "❌ An error occurred during login!" }, { "tr", "❌ Giriş işlemi sırasında bir hata oluştu!" }, { "ar", "❌ حدث خطأ أثناء عملية تسجيل الدخول!" } } },
                // کلیدهای ثبت رویدادهای ورود همراه با مختصات مکانی در تاریخچه اعلانات سرور              
                { "PCal_Security_Log_LoginSuccessLoc", new Dictionary<string, string> { { "fa", "مدیر {0} با موفقیت وارد پنل سیستم شد. (موقعیت مکانی: {1})" }, { "en", "Admin {0} logged into the system panel. (Location: {1})" }, { "tr", "Yönetici {0} sistem paneline giriş yaptı. (Konum: {1})" }, { "ar", "قام المدير {0} بتسجيل الدخول إلى لوحة النظام. (الموقع: {1})" } } },
                { "PCal_Security_Log_LoginFailedLoc", new Dictionary<string, string> { { "fa", "تلاش ناموفق برای ورود به سیستم با نام کاربری {0} ثبت شد. (موقعیت مکانی: {1})" }, { "en", "Failed login attempt recorded for username {0}. (Location: {1})" }, { "tr", "{0} kullanıcı adı ile başarısız giriş denemesi kaydedildi. (Konum: {1})" }, { "ar", "تم تسجيل محاولة دخول فاشلة باسم المستخدم {0}. (الموقع: {1})" } } },
                { "PCal_Security_Log_LoginFrozenLoc", new Dictionary<string, string> { { "fa", "تلاش ورود حساب مسدودشده {0} توسط سیستم مسدود گردید. (موقعیت مکانی: {1})" }, { "en", "Login attempt by frozen account {0} was blocked. (Location: {1})" }, { "tr", "Dondurulmuş {0} hesabının giriş denemesi engellendi. (Konum: {1})" }, { "ar", "تم حظر محاولة الدخول للحساب المجمد {0}. (الموقع: {1})" } } },
                { "PCal_Security_Log_LoginEmptyFieldsLoc", new Dictionary<string, string> { { "fa", "تلاش ورود ناقص (فیلدهای خالی) در صفحه لاگین ثبت شد. (موقعیت مکانی: {1})" }, { "en", "Incomplete login attempt (empty fields) recorded. (Location: {1})" }, { "tr", "Giriş sayfasında eksik bilgi ile giriş denemesi kaydedildi. (Konum: {1})" }, { "ar", "تم تسجيل محاولة دخول ناقصة (حقول فارغة). (الموقع: {1})" } } },
                { "PCal_Loc_UnknownLocation", new Dictionary<string, string> { { "fa", "نامشخص / عدم دسترسی GPS" }, { "en", "Unknown / GPS Denied" }, { "tr", "Bilinmiyor / GPS İzni Yok" }, { "ar", "غير معروف / تم رفض GPS" } } },

                //location
                { "PCal_Loc_NavBtn", new Dictionary<string, string> { { "fa", "مکان‌ها و دسته‌ها" }, { "en", "Locations & Categories" }, { "tr", "Konumlar ve Kategoriler" }, { "ar", "المواقع والفئات" } } },
                { "PCal_Loc_PageTitle", new Dictionary<string, string> { { "fa", "مدیریت مکان‌های مجاز و دسته‌بندی پرسنل" }, { "en", "Allowed Locations & Personnel Categories" }, { "tr", "İzinli Konumlar ve Personel Kategorileri" }, { "ar", "إدارة المواقع المصرح بها وفئات الموظفين" } } },
                { "PCal_Loc_AddLocationBtn", new Dictionary<string, string> { { "fa", "مکان مجاز جدید" }, { "en", "New Allowed Location" }, { "tr", "Yeni İzinli Konum" }, { "ar", "موقع مصرح به جديد" } } },
                { "PCal_Loc_CategoriesSectionTitle", new Dictionary<string, string> { { "fa", "درخت دسته‌بندی سه‌سطحی پرسنل" }, { "en", "3-Level Personnel Category Tree" }, { "tr", "3 Seviyeli Personel Kategori Ağacı" }, { "ar", "شجرة تصنيف الموظفين ثلاثية المستويات" } } },
                                { "PCal_Loc_MainCatLabel", new Dictionary<string, string> { { "fa", "دسته اصلی (مکان / شعبه)" }, { "en", "Main Category (Branch)" }, { "tr", "Ana Kategori (Şube)" }, { "ar", "الفئة الرئيسية (الفرع)" } } },
                { "PCal_Loc_Sub1CatLabel", new Dictionary<string, string> { { "fa", "دسته دوم (واحد / دسته شغلی)" }, { "en", "Second Category (Department)" }, { "tr", "İkinci Kategori (Bölüm)" }, { "ar", "الفئة الثانية (القسم)" } } },
                { "PCal_Loc_Sub2CatLabel", new Dictionary<string, string> { { "fa", "دسته سوم (عنوان کاری)" }, { "en", "Third Category (Job Title)" }, { "tr", "Üçüncü Kategori (Unvan)" }, { "ar", "الفئة الثالثة (المسمى الوظيفي)" } } },
                { "PCal_Loc_CatPlaceholder", new Dictionary<string, string> { { "fa", "عنوان دسته جدید..." }, { "en", "New category title..." }, { "tr", "Yeni kategori adı..." }, { "ar", "اسم الفئة الجديدة..." } } },
                { "PCal_Loc_SelectMainParent", new Dictionary<string, string> { { "fa", "انتخاب دسته اصلی" }, { "en", "Select Main Category" }, { "tr", "Ana Kategori Seçin" }, { "ar", "اختر الفئة الرئيسية" } } },
                { "PCal_Loc_SelectSub1Parent", new Dictionary<string, string> { { "fa", "انتخاب دسته دوم" }, { "en", "Select Second Category" }, { "tr", "İkinci Kategoriyi Seçin" }, { "ar", "اختر الفئة الثانية" } } },

                { "PCal_Loc_LocationsListTitle", new Dictionary<string, string> { { "fa", "لیست محدوده‌های جغرافیایی مجاز (Geofencing)" }, { "en", "Allowed Geographic Zones List" }, { "tr", "İzinli Coğrafi Bölgeler Listesi" }, { "ar", "قائمة النطاقات الجغرافية المصرح بها" } } },
                { "PCal_Loc_ThName", new Dictionary<string, string> { { "fa", "نام مکان" }, { "en", "Location Name" }, { "tr", "Konum Adı" }, { "ar", "اسم الموقع" } } },
                { "PCal_Loc_ThCoords", new Dictionary<string, string> { { "fa", "مختصات جغرافیایی" }, { "en", "Coordinates" }, { "tr", "Koordinatlar" }, { "ar", "الإحداثيات الجغرافية" } } },
                { "PCal_Loc_ThRadius", new Dictionary<string, string> { { "fa", "شعاع مجاز (متر)" }, { "en", "Radius (Meters)" }, { "tr", "İzinli Yarıçap (Metre)" }, { "ar", "نصف القطر المسموح (متر)" } } },
                { "PCal_Loc_ThAllowedCats", new Dictionary<string, string> { { "fa", "دسته‌های مجاز به تردد" }, { "en", "Allowed Categories" }, { "tr", "İzinli Kategoriler" }, { "ar", "الفئات المصرح لها" } } },
                { "PCal_Loc_AllCategoriesBadge", new Dictionary<string, string> { { "fa", "مجاز برای همه پرسنل" }, { "en", "Allowed for All" }, { "tr", "Tüm Personel İçin İzinli" }, { "ar", "متاح لجميع الموظفين" } } },
                { "PCal_Loc_NoLocationsFound", new Dictionary<string, string> { { "fa", "هیچ مکان مجازی تعریف نشده است (تردد از همه نقاط آزاد است)." }, { "en", "No allowed locations defined (Clock-in/out open everywhere)." }, { "tr", "Tanımlı izinli konum yok (Her yerden geçiş serbest)." }, { "ar", "لم يتم تحديد مواقع مصرح بها (التسجيل متاح من أي مكان)." } } },
                { "PCal_Loc_AddModalTitle", new Dictionary<string, string> { { "fa", "ثبت مکان جغرافیایی مجاز جدید" }, { "en", "Add New Allowed Location" }, { "tr", "Yeni İzinli Konum Ekle" }, { "ar", "إضافة موقع جغرافي مصرح به" } } },
                { "PCal_Loc_EditModalTitle", new Dictionary<string, string> { { "fa", "ویرایش مشخصات مکان مجاز" }, { "en", "Edit Allowed Location" }, { "tr", "İzinli Konumu Düzenle" }, { "ar", "تعديل بيانات الموقع المصرح به" } } },
                { "PCal_Loc_GetMyLocationBtn", new Dictionary<string, string> { { "fa", "دریافت موقعیت فعلی من (GPS)" }, { "en", "Get My Current Location (GPS)" }, { "tr", "Mevcut Konumumu Al (GPS)" }, { "ar", "الحصول على موقعي الحالي (GPS)" } } },

                { "PCal_Loc_AllMainCats", new Dictionary<string, string> { { "fa", "همه شعب / مکان‌ها" }, { "en", "All Branches" }, { "tr", "Tüm Şubeler" }, { "ar", "جميع الفروع" } } },
                { "PCal_Loc_AllSub1Cats", new Dictionary<string, string> { { "fa", "همه واحدها" }, { "en", "All Departments" }, { "tr", "Tüm Bölümler" }, { "ar", "جميع الأقسام" } } },
                { "PCal_Loc_AllSub2Cats", new Dictionary<string, string> { { "fa", "همه عناوین شغلی" }, { "en", "All Job Titles" }, { "tr", "Tüm Unvanlar" }, { "ar", "جميع المسميات" } } },

                { "PCal_Loc_MapClickHint", new Dictionary<string, string> { { "fa", "روی هر نقطه از نقشه کلیک کنید یا نشانگر را جابه‌جا نمایید تا مختصات و دایره شعاع مجاز تنظیم شود." }, { "en", "Click anywhere on the map or drag the marker to set coordinates and geofence radius." }, { "tr", "Koordinatları ve yarıçapı ayarlamak için haritada bir noktaya tıklayın veya işaretçiyi sürükleyin." }, { "ar", "انقر على أي نقطة في الخريطة أو اسحب العلامة لتحديد الإحداثيات ونطاق السماح." } } },
                { "PCal_Loc_ViewOnMapBtn", new Dictionary<string, string> { { "fa", "مشاهده موقعیت روی نقشه" }, { "en", "View Location on Map" }, { "tr", "Konumu Haritada Gör" }, { "ar", "عرض الموقع على الخريطة" } } },
                { "PCal_Loc_AttMapModalTitle", new Dictionary<string, string> { { "fa", "موقعیت جغرافیایی ثبت ورود و خروج" }, { "en", "Clock-In & Clock-Out Geographic Location" }, { "tr", "Giriş ve Çıkış Coğrafi Konumu" }, { "ar", "الموقع الجغرافي لتسجيل الدخول والخروج" } } },
                                // کلیدهای اختصاصی مودال تاییدیه حذف مکان مجاز و دسته‌بندی پرسنل
                { "PCal_Loc_DelLocationTitle", new Dictionary<string, string> { { "fa", "تاییدیه حذف مکان مجاز" }, { "en", "Confirm Location Deletion" }, { "tr", "İzinli Konum Silme Onayı" }, { "ar", "تأكيد حذف الموقع المسموح" } } },
                { "PCal_Loc_DelLocationMsg", new Dictionary<string, string> { { "fa", "آیا از حذف این محدوده جغرافیایی مجاز مطمئن هستید؟" }, { "en", "Are you sure you want to delete this allowed location?" }, { "tr", "Bu izinli coğrafi konumu silmek istediğinizden emin misiniz?" }, { "ar", "هل أنت متأكد من حذف هذا الموقع الجغرافي المسموح؟" } } },
                { "PCal_Loc_DelLocationSub", new Dictionary<string, string> { { "fa", "توجه: پس از حذف، کنترل محدوده GPS برای این مکان متوقف خواهد شد." }, { "en", "Note: GPS geofencing checks for this location will stop after deletion." }, { "tr", "Not: Silme işleminden sonra bu konum için GPS alan kontrolü durdurulacaktır." }, { "ar", "ملاحظة: سيتوقف التحقق من النطاق الجغرافي لهذا الموقع بعد الحذف." } } },

                { "PCal_Loc_DelCategoryTitle", new Dictionary<string, string> { { "fa", "تاییدیه حذف دسته‌بندی" }, { "en", "Confirm Category Deletion" }, { "tr", "Kategori Silme Onayı" }, { "ar", "تأكيد حذف الفئة" } } },
                { "PCal_Loc_DelCategoryMsg", new Dictionary<string, string> { { "fa", "آیا از حذف این دسته‌بندی سازمانی مطمئن هستید؟" }, { "en", "Are you sure you want to delete this category?" }, { "tr", "Bu kategoriyi silmek istediğinizden emin misiniz?" }, { "ar", "هل أنت متأكد من حذف هذه الفئة؟" } } },
                { "PCal_Loc_DelCategorySub", new Dictionary<string, string> { { "fa", "توجه: در صورت وجود زیرمجموعه یا پرسنل متصل، ابتدا آن‌ها را تغییر دهید." }, { "en", "Note: If subcategories or employees are linked, reassign them first." }, { "tr", "Not: Bağlı alt kategoriler veya personel varsa önce onları yeniden atayın." }, { "ar", "ملاحظة: في حال وجود فئات فرعية أو موظفين مرتبطين، يرجى تعديلها أولاً." } } },
                                // کلیدهای مودال درختواره تصویری دسته‌بندی سه‌سطحی
                { "PCal_Loc_TreeModalTitle", new Dictionary<string, string> { { "fa", "نمای درختی و مدیریت تعاملی دسته‌بندی‌ها" }, { "en", "Visual Category Tree & Management" }, { "tr", "Görsel Kategori Ağacı ve Yönetimi" }, { "ar", "الشجرة التفاعلية وإدارة الفئات" } } },
                { "PCal_Loc_AddChildHerePlaceholder", new Dictionary<string, string> { { "fa", "افزودن زیرمجموعه جدید برای این دسته..." }, { "en", "Add new sub-category here..." }, { "tr", "Bu kategoriye yeni alt kategori ekle..." }, { "ar", "إضافة فئة فرعية جديدة هنا..." } } },
                { "PCal_Loc_CategoryUpdatedLog", new Dictionary<string, string> { { "fa", "عنوان دسته‌بندی به {0} تغییر یافت." }, { "en", "Category title was updated to {0}." }, { "tr", "Kategori başlığı {0} olarak güncellendi." }, { "ar", "تم تعديل عنوان الفئة إلى {0}." } } },
                { "PCal_Loc_NoSubItemsHint", new Dictionary<string, string> { { "fa", "زیرمجموعه‌ای ثبت نشده است." }, { "en", "No sub-categories recorded." }, { "tr", "Alt kategori bulunmuyor." }, { "ar", "لا توجد فئات فرعية." } } },
                { "PCal_Loc_ActivePathLabel", new Dictionary<string, string> { { "fa", "مسیر انتخاب‌شده:" }, { "en", "Selected Path:" }, { "tr", "Seçili Yol:" }, { "ar", "المسار المحدد:" } } },

                // کلیدهای خطاهای جی‌پی‌اس و لاگ‌های تاریخچه اعلانات مکانی
                { "PCal_Loc_PermissionDenied", new Dictionary<string, string> { { "fa", "🚫 دسترسی به موقعیت مکانی (GPS) توسط دستگاه رد شد! برای ثبت تردد باید دسترسی لوکیشن را فعال کنید." }, { "en", "🚫 Location (GPS) permission denied! Please enable location access to record attendance." }, { "tr", "🚫 Konum (GPS) izni reddedildi! Geçiş kaydı için konum erişimini açmalısınız." }, { "ar", "🚫 تم رفض إذن الوصول إلى الموقع (GPS)! يرجى تفعيل الموقع لتسجيل الحضور." } } },
                { "PCal_Loc_Unavailable", new Dictionary<string, string> { { "fa", "⚠️ دریافت موقعیت مکانی دستگاه ناموفق بود. لطفاً GPS دستگاه را روشن کرده و دوباره تلاش کنید." }, { "en", "⚠️ Unable to retrieve device location. Please turn on GPS and try again." }, { "tr", "⚠️ Cihaz konumu alınamadı. Lütfen GPS'i açıp tekrar deneyin." }, { "ar", "⚠️ تعذر الحصول على موقع الجهاز. يرجى تشغيل GPS والمحاولة مرة أخرى." } } },
                { "PCal_Loc_InvalidCoords", new Dictionary<string, string> { { "fa", "❌ فرمت عرض یا طول جغرافیایی وارد شده معتبر نیست." }, { "en", "❌ Invalid latitude or longitude coordinates format." }, { "tr", "❌ Geçersiz enlem veya boylam koordinat formatı." }, { "ar", "❌ صيغة الإحداثيات الجغرافية المدخلة غير صحيحة." } } },
                { "PCal_Loc_NoCategoryAccess", new Dictionary<string, string> { { "fa", "⛔ دسته‌بندی شغلی کارمند «{0}» مجوز تردد در هیچ‌یک از مکان‌های تعریف‌شده را ندارد." }, { "en", "⛔ Employee «{0}» category is not authorized for any defined locations." }, { "tr", "⛔ «{0}» adlı personelin kategorisi tanımlı hiçbir konum için yetkili değil." }, { "ar", "⛔ فئة الموظف «{0}» غير مصرح لها بالتسجيل في أي من المواقع المحددة." } } },
                { "PCal_Loc_OutOfRange", new Dictionary<string, string> { { "fa", "📍 خارج از محدوده مجاز! فاصله فعلی {0} تا نزدیک‌ترین مکان مجاز حدود {1} متر است." }, { "en", "📍 Out of allowed range! Current distance for {0} to nearest allowed zone is {1} meters." }, { "tr", "📍 İzinli alan dışındasınız! {0} için en yakın izinli bölgeye mesafe yaklaşık {1} metredir." }, { "ar", "📍 خارج النطاق المسموح! المسافة الحالية للموظف {0} عن أقرب موقع مصرح به هي {1} متر." } } },
                { "PCal_Loc_CategoryAddedLog", new Dictionary<string, string> { { "fa", "دسته‌بندی پرسنلی جدید با عنوان {0} در سیستم ثبت شد." }, { "en", "New personnel category {0} was added to the system." }, { "tr", "{0} adlı yeni personel kategorisi sisteme eklendi." }, { "ar", "تمت إضافة فئة موظفين جديدة باسم {0} في النظام." } } },
                { "PCal_Loc_CategoryDeletedLog", new Dictionary<string, string> { { "fa", "دسته‌بندی پرسنلی {0} توسط مدیر حذف شد." }, { "en", "Personnel category {0} was deleted by admin." }, { "tr", "{0} personel kategorisi yönetici tarafından silindi." }, { "ar", "تم حذف فئة الموظفين {0} بواسطة المدير." } } },
                { "PCal_Loc_LocationAddedLog", new Dictionary<string, string> { { "fa", "مکان مجاز جدید با نام {0} و شعاع {1} متر در سیستم ثبت شد." }, { "en", "New allowed location {0} with {1}m radius was registered." }, { "tr", "{0} adlı ve {1}m yarıçaplı yeni izinli konum kaydedildi." }, { "ar", "تم تسجيل موقع مصرح به جديد باسم {0} ونصف قطر {1} متر." } } },
                { "PCal_Loc_LocationUpdatedLog", new Dictionary<string, string> { { "fa", "مشخصات و محدوده مکان مجاز {0} (شعاع {1} متر) ویرایش شد." }, { "en", "Allowed location {0} ({1}m radius) details were updated." }, { "tr", "{0} izinli konumunun ({1}m yarıçap) bilgileri güncellendi." }, { "ar", "تم تعديل بيانات الموقع المصرح به {0} (نصف قطر {1} متر)." } } },
                { "PCal_Loc_LocationDeletedLog", new Dictionary<string, string> { { "fa", "مکان مجاز {0} از لیست محدوده‌های جغرافیایی حذف شد." }, { "en", "Allowed location {0} was removed from geographic zones." }, { "tr", "{0} izinli konumu coğrafi bölgelerden silindi." }, { "ar", "تم حذف الموقع المصرح به {0} من النطاقات الجغرافية." } } },
                { "PCal_Loc_PersonnelClockInLog", new Dictionary<string, string> { { "fa", "موقعیت ورود کارمند {0} در محدوده «{1}» با مختصات ({2}) ثبت شد." }, { "en", "Clock-in location for {0} recorded at '{1}' ({2})." }, { "tr", "{0} giriş konumu '{1}' bölgesinde ({2}) olarak kaydedildi." }, { "ar", "تم تسجيل موقع دخول الموظف {0} في «{1}» بالإحداثيات ({2})." } } },
                { "PCal_Loc_PersonnelClockOutLog", new Dictionary<string, string> { { "fa", "موقعیت خروج کارمند {0} در محدوده «{1}» با مختصات ({2}) ثبت شد." }, { "en", "Clock-out location for {0} recorded at '{1}' ({2})." }, { "tr", "{0} çıkış konumu '{1}' bölgesinde ({2}) olarak kaydedildi." }, { "ar", "تم تسجيل موقع خروج الموظف {0} في «{1}» بالإحداثيات ({2})." } } },
                { "PCal_Loc_AdminFastInLocLog", new Dictionary<string, string> { { "fa", "ورود سریع کارمند {0} توسط ادمین از موقعیت مکانی ({1}) ثبت شد." }, { "en", "Quick clock-in for {0} recorded by admin from location ({1})." }, { "tr", "{0} için yönetici hızlı girişi ({1}) konumundan kaydedildi." }, { "ar", "تم تسجيل الدخول السريع للموظف {0} بواسطة المدير من الموقع ({1})." } } },
                { "PCal_Loc_AdminFastOutLocLog", new Dictionary<string, string> { { "fa", "خروج سریع کارمند {0} توسط ادمین از موقعیت مکانی ({1}) ثبت شد." }, { "en", "Quick clock-out for {0} recorded by admin from location ({1})." }, { "tr", "{0} için yönetici hızlı çıkışı ({1}) konumundan kaydedildi." }, { "ar", "تم تسجيل الخروج السريع للموظف {0} بواسطة المدير من الموقع ({1})." } } },
                { "PCal_ManageAdmins_PermViewMap", new Dictionary<string, string> { { "fa", "مشاهده نقشه تردد پرسنل" }, { "en", "View Personnel Location Map" }, { "tr", "Personel Konum Haritasını Görüntüle" }, { "ar", "عرض خريطة مواقع الموظفين" } } },
                { "PCal_ManageAdmins_PermManageLocs", new Dictionary<string, string> { { "fa", "مدیریت مکان‌ها و دسته‌بندی‌ها" }, { "en", "Manage Locations & Categories" }, { "tr", "Konumları ve Kategorileri Yönet" }, { "ar", "إدارة المواقع والفئات" } } },
                // کلیدهای آپلود تصویر ادمین و ماژول نمایش پروفایل جامع (ProfileModal)
                { "PCal_AdminModal_ImageSizeError", new Dictionary<string, string> { { "fa", "حجم فایل تصویر نباید بیشتر از ۲۰۰ مگابایت باشد." }, { "en", "Image file size must not exceed 200 MB." }, { "tr", "Resim dosyası boyutu 200 MB'ı geçmemelidir." }, { "ar", "يجب ألا يتجاوز حجم ملف الصورة ٢٠٠ ميجابايت." } } },
                { "PCal_Profile_AdminModalTitle", new Dictionary<string, string> { { "fa", "پروفایل و پرونده مدیر سیستم" }, { "en", "System Admin Profile" }, { "tr", "Sistem Yöneticisi Profili" }, { "ar", "ملف مدير النظام" } } },
                { "PCal_Profile_EmpModalTitle", new Dictionary<string, string> { { "fa", "پرونده و پروفایل پرسنل" }, { "en", "Personnel Profile" }, { "tr", "Personel Profili" }, { "ar", "ملف الموظف" } } },
                { "PCal_Profile_RegisteredAtLabel", new Dictionary<string, string> { { "fa", "تاریخ و روز ثبت‌نام:" }, { "en", "Registration Date & Day:" }, { "tr", "Kayıt Tarihi ve Günü:" }, { "ar", "تاريخ ويوم التسجيل:" } } },
                { "PCal_Profile_RegisteredByLabel", new Dictionary<string, string> { { "fa", "ثبت‌نام شده توسط:" }, { "en", "Registered By:" }, { "tr", "Kaydeden Yönetici:" }, { "ar", "تم التسجيل بواسطة:" } } },
                { "PCal_Profile_SystemInitialLabel", new Dictionary<string, string> { { "fa", "هسته اولیه سیستم" }, { "en", "System Core" }, { "tr", "Sistem Çekirdeği" }, { "ar", "نواة النظام" } } },
                { "PCal_Profile_NotFoundError", new Dictionary<string, string> { { "fa", "⚠️ اطلاعات این کاربر یافت نشد یا از سیستم حذف شده است." }, { "en", "⚠️ User record not found or has been deleted." }, { "tr", "⚠️ Kullanıcı kaydı bulunamadı veya silinmiş." }, { "ar", "⚠️ لم يتم العثور على سجل هذا المستخدم أو تم حذفه." } } },
                { "PCal_Profile_NoViewPermission", new Dictionary<string, string> { { "fa", "⛔ حساب کاربری شما مجوز مشاهده جزئیات پروفایل را ندارد." }, { "en", "⛔ Your account does not have permission to view profile details." }, { "tr", "⛔ Hesabınızın profil detaylarını görüntüleme yetkisi yok." }, { "ar", "⛔ حسابك لا يملك صلاحية عرض تفاصيل الملف الشخصي." } } },
                { "PCal_Profile_ViewAdminLog", new Dictionary<string, string> { { "fa", "مدیر {0} پرونده و پروفایل مدیر {1} را مشاهده کرد." }, { "en", "Admin {0} viewed admin {1} profile." }, { "tr", "Yönetici {0}, {1} yöneticisinin profilini görüntüledi." }, { "ar", "قام المدير {0} بعرض ملف المدير {1}." } } },
                { "PCal_Profile_ViewEmpLog", new Dictionary<string, string> { { "fa", "مدیر {0} پرونده و پروفایل پرسنلی کارمند {1} را مشاهده کرد." }, { "en", "Admin {0} viewed employee {1} profile." }, { "tr", "Yönetici {0}, {1} adlı personelin profilini görüntüledi." }, { "ar", "قام المدير {0} بعرض ملف الموظف {1}." } } },
                //کلیدهای ترجمه صفحه ماهنامه و خروجی اکسل/چاپ 
                { "PCal_Monthly_NavBtn", new Dictionary<string, string> { { "fa", "ماهنامه کارکرد" }, { "en", "Monthly Timesheet" }, { "tr", "Aylık Puantaj" }, { "ar", "سجل الدوام الشهري" } } },
                { "PCal_Monthly_PageTitle", new Dictionary<string, string> { { "fa", "ماهنامه جامع و عملیات کارکرد روزانه پرسنل" }, { "en", "Comprehensive Monthly Timesheet & Daily Overrides" }, { "tr", "Kapsamlı Aylık Puantaj ve Günlük Düzenleme" }, { "ar", "سجل الدوام الشهري الشامل وتعديل الأيام" } } },
                { "PCal_Monthly_SelectEmployee", new Dictionary<string, string> { { "fa", "انتخاب پرسنل:" }, { "en", "Select Employee:" }, { "tr", "Personel Seçin:" }, { "ar", "اختر الموظف:" } } },
                { "PCal_Monthly_ExportExcelBtn", new Dictionary<string, string> { { "fa", "خروجی اکسل (CSV)" }, { "en", "Export Excel (CSV)" }, { "tr", "Excel İndir (CSV)" }, { "ar", "تصدير إكسل (CSV)" } } },
                { "PCal_Monthly_PrintBtn", new Dictionary<string, string> { { "fa", "چاپ ماهنامه" }, { "en", "Print Sheet" }, { "tr", "Yazdır" }, { "ar", "طباعة السجل" } } },
                { "PCal_Monthly_StatusComplete", new Dictionary<string, string> { { "fa", "کامل موظفی" }, { "en", "Complete" }, { "tr", "Tam Mesai" }, { "ar", "دوام كامل" } } },
                { "PCal_Monthly_StatusIncomplete", new Dictionary<string, string> { { "fa", "ناقص موظفی" }, { "en", "Incomplete" }, { "tr", "Eksik Mesai" }, { "ar", "دوام ناقص" } } },
                { "PCal_Monthly_StatusAbsent", new Dictionary<string, string> { { "fa", "غیبت / بدون کارکرد" }, { "en", "Absent" }, { "tr", "Devamsız" }, { "ar", "غياب" } } },
                { "PCal_Monthly_StatusHoliday", new Dictionary<string, string> { { "fa", "روز تعطیل" }, { "en", "Holiday" }, { "tr", "Tatil Günü" }, { "ar", "يوم عطلة" } } },
                { "PCal_Monthly_ManualOverrideTitle", new Dictionary<string, string> { { "fa", "ثبت / اصلاح دستی ساعت نهایی روز" }, { "en", "Manual Daily Final Hours Override" }, { "tr", "Günlük Kesin Saat Manuel Düzenleme" }, { "ar", "تعديل الساعات النهائية لليوم يدوياً" } } },
                { "PCal_Monthly_LogsCountLabel", new Dictionary<string, string> { { "fa", "تعداد تردد" }, { "en", "Logs" }, { "tr", "Kayıt" }, { "ar", "حركات" } } },
                { "PCal_Monthly_LatePenaltyLabel", new Dictionary<string, string> { { "fa", "کسر دیرکرد:" }, { "en", "Late Deduction:" }, { "tr", "Geç Kalma Kesintisi:" }, { "ar", "خصم التأخير:" } } },
                { "PCal_Monthly_HasOvertimeBadge", new Dictionary<string, string> { { "fa", "⏱️ + اضافه کاری" }, { "en", "⏱️ + Overtime" }, { "tr", "⏱️ + Fazla Mesai" }, { "ar", "⏱️ + عمل إضافي" } } },
                //کلیدهای وضعیت‌های مرخصی و عملیات تردد
                { "PCal_Monthly_PaidLeave", new Dictionary<string, string> { { "fa", "مرخصی با حقوق (بدون کسر)" }, { "en", "Paid Leave (No Deduction)" }, { "tr", "Ücretli İzin (Kesintisiz)" }, { "ar", "إجازة مدفوعة الأجر (بدون خصم)" } } },
                { "PCal_Monthly_SickLeave", new Dictionary<string, string> { { "fa", "مرخصی استعلاجی پزشکی (بدون کسر)" }, { "en", "Medical / Sick Leave (No Deduction)" }, { "tr", "Sağlık / Raporlu İzin (Kesintisiz)" }, { "ar", "إجازة مرضية / طبية (بدون خصم)" } } },
                { "PCal_Monthly_UnpaidLeave", new Dictionary<string, string> { { "fa", "مرخصی بدون حقوق (کسر موظفی روز)" }, { "en", "Unpaid Leave (Deduct Daily Hours)" }, { "tr", "Ücretsiz İzin (Günlük Mesai Kesintisi)" }, { "ar", "إجازة بدون راتب (خصم ساعات اليوم)" } } },
                { "PCal_Monthly_MergeLogsBtn", new Dictionary<string, string> { { "fa", "ادغام ترددها به یک ورود و خروج واحد" }, { "en", "Merge Logs into Single Entry/Exit" }, { "tr", "Giriş/Çıkışları Tek Kayıtta Birleştir" }, { "ar", "دمج الحركات في دخول وخروج واحد" } } },
                { "PCal_Emp_HireDateLabel", new Dictionary<string, string> { { "fa", "تاریخ شروع همکاری" }, { "en", "Employment Start Date" }, { "tr", "İşe Başlama Tarihi" }, { "ar", "تاريخ مباشرة العمل" } } },
                { "PCal_Emp_HireDateAfterAttendanceErr", new Dictionary<string, string> { { "fa", "❌ خطا: تاریخ شروع همکاری نمی‌تواند بعد از اولین حضور ثبت‌شده پرسنل ({0}) باشد!" }, { "en", "❌ Error: Employment start date cannot be later than the employee's first recorded attendance ({0})!" }, { "tr", "❌ Hata: İşe başlama tarihi, personelin ilk kayıtlı girişinden ({0}) sonra olamaz!" }, { "ar", "❌ خطأ: لا يمكن أن يكون تاريخ مباشرة العمل بعد أول حضور مسجل للموظف ({0})!" } } },
                //pagination             
                { "PCal_Table_ShowAllBtn", new Dictionary<string, string> { { "fa", "نمایش یکجای همه" }, { "en", "Show All Items" }, { "tr", "Tüm Kayıtları Göster" }, { "ar", "عرض جميع السجلات" } } },
                { "PCal_Sort_Alphabetical", new Dictionary<string, string> { { "fa", "🔤 مرتب‌سازی بر اساس حروف الفبا" }, { "en", "🔤 Sort Alphabetically (A-Z)" }, { "tr", "🔤 Alfabetik Sırala (A-Z)" }, { "ar", "🔤 ترتيب أبجدي" } } },
                { "PCal_Sort_ByDate", new Dictionary<string, string> { { "fa", "📅 مرتب‌سازی بر اساس تاریخ" }, { "en", "📅 Sort by Date" }, { "tr", "📅 Tarihe Göre Sırala" }, { "ar", "📅 ترتيب حسب التاريخ" } } },

                //سند قطعی ماهنامه و مالی
                { "PCal_Archive_BtnOpenModal", new Dictionary<string, string> { { "fa", "📌 ثبت / ویرایش سند قطعی ماه" }, { "en", "📌 Finalize / Edit Month Record" }, { "tr", "📌 Kesin Ay Kaydı Oluştur / Düzenle" }, { "ar", "📌 اعتماد / تعديل سجل الشهر النهائي" } } },
                { "PCal_Archive_ModalTitle", new Dictionary<string, string> { { "fa", "ثبت قطعی سند کارکرد ماهانه و تسویه حقوق" }, { "en", "Finalize Monthly Timesheet & Salary Settlement" }, { "tr", "Kesin Aylık Puantaj ve Maaş Hesaplaşması" }, { "ar", "اعتماد كشف الدوام الشهري وتسوية الراتب" } } },
                { "PCal_Archive_LockedBanner", new Dictionary<string, string> { { "fa", "🔒 سند قطعی این ماه قبلاً در تاریخ {0} ثبت شده است (در صورت ثبت مجدد، همین سند به‌روزرسانی می‌شود)." }, { "en", "🔒 This month's record was already finalized on {0} (saving again will update this single record)." }, { "tr", "🔒 Bu ayın kesin kaydı {0} tarihinde oluşturuldu (tekrar kaydetmek mevcut kaydı günceller)." }, { "ar", "🔒 تم اعتماد سجل هذا الشهر مسبقاً بتاريخ {0} (إعادة الحفظ ستقوم بتحديث نفس السجل)." } } },
                { "PCal_Fin_PreviousDebtLabel", new Dictionary<string, string> { { "fa", "مانده بدهی / مساعده قبلی به شرکت:" }, { "en", "Previous Debt / Advance Balance:" }, { "tr", "Önceki Borç / Avans Bakiyesi:" }, { "ar", "رصيد الديون / السلف السابقة:" } } },
                { "PCal_Fin_NewAdvanceLabel", new Dictionary<string, string> { { "fa", "مساعده جدید دریافتی در این ماه:" }, { "en", "New Advance Taken This Month:" }, { "tr", "Bu Ay Alınan Yeni Avans:" }, { "ar", "السلفة الجديدة المستلمة هذا الشهر:" } } },
                { "PCal_Fin_MonthlySalaryLabel", new Dictionary<string, string> { { "fa", "کل حقوق تاییدشده این ماه:" }, { "en", "Approved Gross Salary This Month:" }, { "tr", "Bu Ay Onaylanan Toplam Maaş:" }, { "ar", "إجمالي الراتب المعتمد هذا الشهر:" } } },
                { "PCal_Fin_DebtPaidLabel", new Dictionary<string, string> { { "fa", "مبلغ کسرشده بابت بدهی/مساعده:" }, { "en", "Debt / Advance Deducted This Month:" }, { "tr", "Bu Ay Maaştan Kesilen Borç/Avans:" }, { "ar", "المبلغ المخصوم للسداد هذا الشهر:" } } },
                { "PCal_Fin_NetPaidLabel", new Dictionary<string, string> { { "fa", "خالص حقوق پرداخت‌شده به پرسنل:" }, { "en", "Net Salary Paid to Employee:" }, { "tr", "Personele Ödenen Net Maaş:" }, { "ar", "صافي الراتب المدفوع للموظف:" } } },
                { "PCal_Fin_RemainingDebtLabel", new Dictionary<string, string> { { "fa", "مانده بدهی منتقل‌شده به ماه بعد:" }, { "en", "Remaining Debt Carried Forward:" }, { "tr", "Gelecek Aya Devreden Kalan Borç:" }, { "ar", "الرصيد المتبقي المرحل للشهر القادم:" } } },
                { "PCal_Notif_MonthlyArchived", new Dictionary<string, string> { { "fa", "سند قطعی ماه {0}/{1} و تسویه مالی پرسنل {2} توسط {3} ثبت/به‌روزرسانی شد." }, { "en", "Final record for {0}/{1} and financial settlement for {2} was saved/updated by {3}." }, { "tr", "{2} personelinin {0}/{1} kesin puantaj ve maaş kaydı {3} tarafından kaydedildi/güncellendi." }, { "ar", "تم حفظ/تحديث السجل النهائي لشهر {0}/{1} والتسوية المالية للموظف {2} بواسطة {3}." } } },
                { "PCal_Fin_TotalDebtLabel", new Dictionary<string, string> { { "fa", "جمع کل بدهی به شرکت (با مساعده این ماه):" }, { "en", "Total Debt to Company (Incl. This Month):" }, { "tr", "Şirkete Toplam Borç (Bu Ay Dahil):" }, { "ar", "إجمالي الديون للشركة (شاملاً هذا الشهر):" } } },
                // کلیدهای صفحه ثبت نهایی کارکرد ماهانه و بررسی اضافه‌کاری
                { "PCal_Archive_BackBtn", new Dictionary<string, string> { { "fa", "بازگشت" }, { "en", "Back" }, { "tr", "Geri" }, { "ar", "رجوع" } } },
                { "PCal_Archive_NotFoundErr", new Dictionary<string, string> { { "fa", "اطلاعات کارمند یا ماهنامه یافت نشد." }, { "en", "Employee or monthly sheet data not found." }, { "tr", "Personel veya aylık puantaj bilgisi bulunamadı." }, { "ar", "لم يتم العثور على بيانات الموظف أو السجل الشهري." } } },
                { "PCal_Archive_BackToPanelBtn", new Dictionary<string, string> { { "fa", "بازگشت به پنل مدیریت" }, { "en", "Back to Admin Panel" }, { "tr", "Yönetim Paneline Dön" }, { "ar", "العودة إلى لوحة الإدارة" } } },
                { "PCal_Archive_RegularRangeBadge", new Dictionary<string, string> { { "fa", "بازه موظفی: {0} تا {1}" }, { "en", "Regular Shift: {0} to {1}" }, { "tr", "Normal Mesai: {0} - {1}" }, { "ar", "الدوام الرسمي: {0} إلى {1}" } } },
                { "PCal_Archive_IssuedBadge", new Dictionary<string, string> { { "fa", "سند قطعی صادر شده ({0})" }, { "en", "Finalized Record Issued ({0})" }, { "tr", "Kesin Kayıt Oluşturuldu ({0})" }, { "ar", "تم إصدار السجل النهائي ({0})" } } },
                { "PCal_Archive_DraftBadge", new Dictionary<string, string> { { "fa", "پیش‌نویس (هنوز قفل نشده است)" }, { "en", "Draft (Not Locked Yet)" }, { "tr", "Taslak (Henüz Kilitlenmedi)" }, { "ar", "مسودة (غير مقفل بعد)" } } },
                { "PCal_Archive_SidePanelTitle", new Dictionary<string, string> { { "fa", "کنترل نهایی و قفل کارکرد ماهانه" }, { "en", "Final Control & Lock Monthly Work" }, { "tr", "Kesin Kontrol ve Aylık Mesai Kilitleme" }, { "ar", "المراجعة النهائية وقفل الدوام الشهري" } } },
                { "PCal_Archive_RawOvertimeLabel", new Dictionary<string, string> { { "fa", "اضافه‌کاری (خام):" }, { "en", "Overtime (Raw):" }, { "tr", "Fazla Mesai (Ham):" }, { "ar", "العمل الإضافي (الخام):" } } },
                { "PCal_Archive_OvertimeReviewTitle", new Dictionary<string, string> { { "fa", "وضعیت بررسی اضافه‌کاری‌ها:" }, { "en", "Overtime Review Status:" }, { "tr", "Fazla Mesai İnceleme Durumu:" }, { "ar", "حالة مراجعة العمل الإضافي:" } } },
                { "PCal_Archive_PendingOvertimeCount", new Dictionary<string, string> { { "fa", "{0} روز دارای اضافه‌کاری در انتظار تایید یا رد دستی شماست." }, { "en", "{0} days with overtime are pending your manual approval/rejection." }, { "tr", "{0} günlük fazla mesai manuel onay veya reddinizi bekliyor." }, { "ar", "يوجد {0} أيام عمل إضافي بانتظار الموافقة أو الرفض اليدوي." } } },
                { "PCal_Archive_AllOvertimeResolved", new Dictionary<string, string> { { "fa", "وضعیت اضافه‌کاری تمام روزهای ماه تعیین تکلیف شده است." }, { "en", "Overtime status for all days of the month has been resolved." }, { "tr", "Ayın tüm günleri için fazla mesai durumu sonuçlandırıldı." }, { "ar", "تم حسم حالة العمل الإضافي لجميع أيام الشهر." } } },
                { "PCal_Archive_ManagerNoteLabel", new Dictionary<string, string> { { "fa", "یادداشت مدیر برای سند این ماه:" }, { "en", "Manager Note for This Month's Record:" }, { "tr", "Bu Ayın Kaydı İçin Yönetici Notu:" }, { "ar", "ملاحظة المدير لسجل هذا الشهر:" } } },
                { "PCal_Archive_ManagerNotePlaceholder", new Dictionary<string, string> { { "fa", "توضیحات ثبت نهایی کارکرد..." }, { "en", "Final timesheet notes..." }, { "tr", "Kesin puantaj açıklamaları..." }, { "ar", "ملاحظات اعتماد الدوام النهائي..." } } },
                { "PCal_Archive_LockFinalBtn", new Dictionary<string, string> { { "fa", "ثبت و قفل نهایی کارکرد ماهانه" }, { "en", "Finalize & Lock Monthly Timesheet" }, { "tr", "Aylık Puantajı Onayla ve Kilitle" }, { "ar", "اعتماد وقفل كشف الدوام الشهري" } } },
                { "PCal_Archive_TableCardTitle", new Dictionary<string, string> { { "fa", "جدول قطعی روزهای ماه و مدیریت اضافه‌کاری" }, { "en", "Finalized Monthly Days & Overtime Management" }, { "tr", "Kesin Aylık Günler ve Fazla Mesai Yönetimi" }, { "ar", "جدول أيام الشهر النهائي وإدارة العمل الإضافي" } } },
                { "PCal_Archive_LockedSummaryBadge", new Dictionary<string, string> { { "fa", "جمع قطعی قفل‌شده: {0} موظفی + {1} اضافه‌کاری تاییدشده" }, { "en", "Locked Total: {0} Regular + {1} Approved Overtime" }, { "tr", "Kilitli Toplam: {0} Normal + {1} Onaylı Fazla Mesai" }, { "ar", "المجموع المقفل: {0} رسمي + {1} إضافي معتمد" } } },
                //کلیدهای وضعیت اضافه‌کاری
                { "PCal_Archive_EmptyGuideMsg", new Dictionary<string, string> { { "fa", "هنوز سند قطعی برای این ماه صادر نشده است. با کلیک روی دکمه «ثبت و قفل نهایی کارکرد ماهانه»، جدول روزها قفل شده و دکمه‌های تایید/رد اضافه‌کاری فعال می‌شوند." }, { "en", "No finalized record issued for this month yet. Click 'Finalize & Lock Monthly Timesheet' to lock days and enable overtime approval/rejection." }, { "tr", "Bu ay için henüz kesin kayıt oluşturulmadı. Günleri kilitlemek ve fazla mesai onay/red butonlarını açmak için 'Aylık Puantajı Onayla ve Kilitle' butonuna tıklayın." }, { "ar", "لم يتم إصدار سجل نهائي لهذا الشهر بعد. اضغط على زر «اعتماد وقفل كشف الدوام الشهري» لقفل الأيام وتفعيل أزرار الموافقة والرفض." } } },
                { "PCal_Archive_ThOvertimeReview", new Dictionary<string, string> { { "fa", "بررسی اضافه‌کاری (تایید / رد)" }, { "en", "Overtime Review (Approve / Reject)" }, { "tr", "Fazla Mesai İncelemesi (Onay / Red)" }, { "ar", "مراجعة العمل الإضافي (موافقة / رفض)" } } },
                { "PCal_Archive_StatusApproved", new Dictionary<string, string> { { "fa", "تایید شده ({0})" }, { "en", "Approved ({0})" }, { "tr", "Onaylandı ({0})" }, { "ar", "معتمد ({0})" } } },
                { "PCal_Archive_StatusRejected", new Dictionary<string, string> { { "fa", "رد شده ({0})" }, { "en", "Rejected ({0})" }, { "tr", "Reddedildi ({0})" }, { "ar", "مرفوض ({0})" } } },
                { "PCal_Archive_StatusPending", new Dictionary<string, string> { { "fa", "در انتظار تایید ({0})" }, { "en", "Pending Approval ({0})" }, { "tr", "Onay Bekliyor ({0})" }, { "ar", "بانتظار الموافقة ({0})" } } },
                { "PCal_Archive_BtnApprove", new Dictionary<string, string> { { "fa", "تایید" }, { "en", "Approve" }, { "tr", "Onayla" }, { "ar", "موافقة" } } },
                { "PCal_Archive_BtnReject", new Dictionary<string, string> { { "fa", "رد" }, { "en", "Reject" }, { "tr", "Reddet" }, { "ar", "رفض" } } },
                { "PCal_Archive_BtnSaveLog", new Dictionary<string, string> { { "fa", "ثبت تردد" }, { "en", "Save Log" }, { "tr", "Kaydet" }, { "ar", "حفظ الحركة" } } },
                { "PCal_Archive_SaveSuccessMsg", new Dictionary<string, string> { { "fa", "سند قطعی کارکرد ماهانه با موفقیت صادر و قفل شد." }, { "en", "Monthly timesheet record was successfully finalized and locked." }, { "tr", "Aylık kesin puantaj kaydı başarıyla oluşturuldu ve kilitlendi." }, { "ar", "تم إصدار وقفل سجل الدوام الشهري النهائي بنجاح." } } },
                { "PCal_Archive_SaveErrorMsg", new Dictionary<string, string> { { "fa", "خطا در صدور سند قطعی؛ لطفاً سطح دسترسی خود را بررسی کنید." }, { "en", "Error finalizing record; please check your permissions." }, { "tr", "Kesin kayıt oluşturulurken hata oluştu; lütfen yetkilerinizi kontrol edin." }, { "ar", "خطأ في إصدار السجل النهائي؛ يرجى التحقق من صلاحياتك." } } },
                { "PCal_Archive_OvertimeApprovedMsg", new Dictionary<string, string> { { "fa", "اضافه‌کاری روز {0} ({1}) به میزان {2} تایید شد." }, { "en", "Overtime on {0} ({1}) for {2} was approved." }, { "tr", "{0} ({1}) tarihli {2} fazla mesai onaylandı." }, { "ar", "تمت الموافقة على العمل الإضافي ليوم {0} ({1}) بمقدار {2}." } } },
                { "PCal_Archive_OvertimeRejectedMsg", new Dictionary<string, string> { { "fa", "اضافه‌کاری روز {0} ({1}) رد شد و از جمع کل ماه کسر گردید." }, { "en", "Overtime on {0} ({1}) was rejected and deducted from the monthly total." }, { "tr", "{0} ({1}) tarihli fazla mesai reddedildi ve aylık toplamdan düşüldü." }, { "ar", "تم رفض العمل الإضافي ليوم {0} ({1}) وخصمه من إجمالي الشهر." } } },
                { "PCal_Archive_LogAddedMsg", new Dictionary<string, string> { { "fa", "تردد جدید ({0} تا {1}) برای روز {2} با موفقیت ثبت شد." }, { "en", "New attendance log ({0} to {1}) on {2} was successfully recorded." }, { "tr", "{2} tarihi için yeni geçiş ({0} - {1}) başarıyla kaydedildi." }, { "ar", "تم تسجيل حركة جديدة ({0} إلى {1}) ليوم {2} بنجاح." } } },
                { "PCal_Archive_LogEditedMsg", new Dictionary<string, string> { { "fa", "ویرایش ساعت تردد با موفقیت ذخیره شد." }, { "en", "Attendance time edit was saved successfully." }, { "tr", "Geçiş saati düzenlemesi başarıyla kaydedildi." }, { "ar", "تم حفظ تعديل وقت الحضور بنجاح." } } },
                { "PCal_Archive_LogDeletedMsg", new Dictionary<string, string> { { "fa", "تردد انتخاب‌شده از سند قطعی حذف شد." }, { "en", "Selected attendance log was removed from the finalized record." }, { "tr", "Seçilen geçiş kaydı kesin belgeden silindi." }, { "ar", "تم حذف حركة الحضور المحددة من السجل النهائي." } } },
                { "PCal_Archive_DayEditedMsg", new Dictionary<string, string> { { "fa", "تغییرات دستی روز با موفقیت در سند قطعی ذخیره شد." }, { "en", "Manual daily changes were saved to the finalized record." }, { "tr", "Günlük manuel değişiklikler kesin belgeye kaydedildi." }, { "ar", "تم حفظ التعديلات اليدوية لليوم في السجل النهائي بنجاح." } } },
                { "PCal_Archive_InvalidTimeFormatErr", new Dictionary<string, string> { { "fa", "فرمت ساعت وارد شده نامعتبر است؛ لطفاً ساعت را به صورت صحیح (مثلاً 07:30) وارد کنید." }, { "en", "Invalid time format; please enter a valid time (e.g. 07:30)." }, { "tr", "Geçersiz saat formatı; lütfen doğru formatta girin (örn. 07:30)." }, { "ar", "صيغة الوقت المدخلة غير صالحة؛ يرجى الإدخال بشكل صحيح (مثل 07:30)." } } },
                { "PCal_Archive_EndBeforeStartErr", new Dictionary<string, string> { { "fa", "ساعت خروج باید بزرگ‌تر از ساعت ورود باشد." }, { "en", "Clock-out time must be later than clock-in time." }, { "tr", "Çıkış saati giriş saatinden büyük olmalıdır." }, { "ar", "يجب أن يكون وقت الخروج أكبر من وقت الدخول." } } },
                { "PCal_Archive_DuplicateTimeErr", new Dictionary<string, string> { { "fa", "این بازه زمانی ({0} تا {1}) قبلاً در همین روز ثبت شده است و امکان ثبت تایم تکراری وجود ندارد." }, { "en", "This time range ({0} to {1}) is already recorded on this day; duplicate entries are not allowed." }, { "tr", "Bu zaman aralığı ({0} - {1}) bu gün için zaten kayıtlı; mükerrer kayıt yapılamaz." }, { "ar", "هذا النطاق الزمني ({0} إلى {1}) مسجل مسبقاً في نفس اليوم ولا يمكن تكراره." } } },
                { "PCal_Archive_OverlapTimeErr", new Dictionary<string, string> { { "fa", "تداخل زمانی: بازه انتخابی ({0} تا {1}) با تردد ثبت‌شده ({2} تا {3}) هم‌پوشانی دارد." }, { "en", "Time overlap: Selected range ({0} to {1}) overlaps with existing record ({2} to {3})." }, { "tr", "Zaman çakışması: Seçilen aralık ({0} - {1}) mevcut kayıt ({2} - {3}) ile çakışıyor." }, { "ar", "تداخل زمني: النطاق المحدد ({0} إلى {1}) يتداخل مع السجل الموجود ({2} إلى {3})." } } },
                // کلیدهای کارت‌های دو ستونه کیوسک و مودال پروفایل/تردد کارمند
                { "PCal_MainHome_StatusPresentByAdmin", new Dictionary<string, string> { { "fa", "حاضر (ثبت ادمین)" }, { "en", "Present (By Admin)" }, { "tr", "Mevcut (Yönetici Kaydı)" }, { "ar", "حاضر (بواسطة المدير)" } } },
                { "PCal_Kiosk_ProfileModalTitle", new Dictionary<string, string> { { "fa", "پروفایل پرسنل و ثبت تردد" }, { "en", "Employee Profile & Attendance" }, { "tr", "Personel Profili ve Geçiş Kaydı" }, { "ar", "ملف الموظف وتسجيل الحضور" } } },
                { "PCal_Kiosk_WorkplaceLabel", new Dictionary<string, string> { { "fa", "محل کار / واحد:" }, { "en", "Workplace / Dept:" }, { "tr", "Çalışma Yeri / Birim:" }, { "ar", "مكان العمل / القسم:" } } },
                { "PCal_Kiosk_JobTitleLabel", new Dictionary<string, string> { { "fa", "شغل / سمت:" }, { "en", "Job Title:" }, { "tr", "Unvan / Görev:" }, { "ar", "المسمى الوظيفي:" } } },
                { "PCal_Kiosk_TodayDateLabel", new Dictionary<string, string> { { "fa", "تاریخ امروز:" }, { "en", "Today's Date:" }, { "tr", "Bugünün Tarihi:" }, { "ar", "تاريخ اليوم:" } } },
                { "PCal_CalType_Persian", new Dictionary<string, string> { { "fa", "تقویم شمسی" }, { "en", "Persian Calendar" }, { "tr", "Hicri Şemsi Takvim" }, { "ar", "التقويم الشمسي" } } },
                { "PCal_CalType_Gregorian", new Dictionary<string, string> { { "fa", "تقویم میلادی" }, { "en", "Gregorian Calendar" }, { "tr", "Miladi Takvim" }, { "ar", "التقويم الميلادي" } } },
                { "PCal_CalType_Hijri", new Dictionary<string, string> { { "fa", "تقویم هجری قمری" }, { "en", "Hijri Calendar" }, { "tr", "Hicri Kameri Takvim" }, { "ar", "التقويم الهجري" } } },
                { "PCal_CalType_Turkish", new Dictionary<string, string> { { "fa", "تقویم ترکی" }, { "en", "Turkish Calendar" }, { "tr", "Türkçe Takvim" }, { "ar", "التقويم التركي" } } },
                // کلیدهای دسترسی سریع در ماژول پروفایل شیشه‌ای
                { "PCal_Profile_QuickLinksTitle", new Dictionary<string, string> { { "fa", "دسترسی مستقیم به صفحات پرونده:" }, { "en", "Quick Access to Employee Pages:" }, { "tr", "Personel Sayfalarına Hızlı Erişim:" }, { "ar", "الوصول السريع إلى صفحات الموظف:" } } },
                { "PCal_Profile_OpenFinalArchiveBtn", new Dictionary<string, string> { { "fa", "ثبت نهایی کارکرد" }, { "en", "Finalize Timesheet" }, { "tr", "Kesin Puantaj" }, { "ar", "اعتماد الدوام النهائي" } } },
                { "PCal_Profile_ActivityPlaceLabel", new Dictionary<string, string> { { "fa", "محل فعالیت / شغل:" }, { "en", "Workplace / Role:" }, { "tr", "Çalışma Yeri / Görev:" }, { "ar", "مكان العمل / الوظيفة:" } } },                     
                // کلیدهای اعلان‌های ویرایش پرونده پرسنل از داخل پنجره پروفایل
                { "PCal_Profile_EditBasicInfoLog", new Dictionary<string, string> { { "fa", "مشخصات هویتی پرسنل {0} توسط {1} در پروفایل ویرایش شد." }, { "en", "Identity details of employee {0} were edited in profile by {1}." }, { "tr", "{0} personelinin kimlik bilgileri profil üzerinden {1} tarafından düzenlendi." }, { "ar", "تم تعديل البيانات الشخصية للموظف {0} في الملف الشخصي بواسطة {1}." } } },
                { "PCal_Profile_EditAvatarLog", new Dictionary<string, string> { { "fa", "تصویر پروفایل پرسنل {0} توسط {1} تغییر یافت." }, { "en", "Profile photo of employee {0} was updated by {1}." }, { "tr", "{0} personelinin profil fotoğrafı {1} tarafından güncellendi." }, { "ar", "تم تحديث الصورة الشخصية للموظف {0} بواسطة {1}." } } },
                { "PCal_Profile_EditCategoryLog", new Dictionary<string, string> { { "fa", "محل فعالیت / شغل پرسنل {0} ({1}) توسط {2} در پروفایل تغییر یافت." }, { "en", "Workplace / role of employee {0} ({1}) was updated in profile by {2}." }, { "tr", "{0} personelinin çalışma yeri / görevi ({1}) profil üzerinden {2} tarafından güncellendi." }, { "ar", "تم تغيير مكان عمل / وظيفة الموظف {0} ({1}) في الملف الشخصي بواسطة {2}." } } },
                { "PCal_Profile_EditHireDateLog", new Dictionary<string, string> { { "fa", "تاریخ شروع همکاری پرسنل {0} به {1} توسط {2} در پروفایل تغییر یافت." }, { "en", "Hire date of employee {0} was changed to {1} in profile by {2}." }, { "tr", "{0} personelinin işe başlama tarihi profil üzerinden {2} tarafından {1} olarak değiştirildi." }, { "ar", "تم تغيير تاريخ بدء عمل الموظف {0} إلى {1} في الملف الشخصي بواسطة {2}." } } },

                { "PCal_Kiosk_ClockInTimeLabel", new Dictionary<string, string> { { "fa", "ساعت ورود:" }, { "en", "Clock-In Time:" }, { "tr", "Giriş Saati:" }, { "ar", "وقت الدخول:" } } },
                { "PCal_Kiosk_ElapsedDurationLabel", new Dictionary<string, string> { { "fa", "مدت حضور تا این لحظه:" }, { "en", "Duration So Far:" }, { "tr", "Şu Ana Kadarki Süre:" }, { "ar", "مدة الحضور حتى الآن:" } } },
                { "PCal_Kiosk_OvertimeSoFarLabel", new Dictionary<string, string> { { "fa", "اضافه‌کاری تا این لحظه:" }, { "en", "Overtime So Far:" }, { "tr", "Şu Ana Kadarki Fazla Mesai:" }, { "ar", "العمل الإضافي حتى الآن:" } } },
                { "PCal_Kiosk_RegularSoFarLabel", new Dictionary<string, string> { { "fa", "کارکرد موظفی تا این لحظه:" }, { "en", "Regular Work So Far:" }, { "tr", "Şu Ana Kadarki Normal Mesai:" }, { "ar", "الدوام الرسمي حتى الآن:" } } },
                { "PCal_Kiosk_TodayLogsLabel", new Dictionary<string, string> { { "fa", "ترددهای امروز:" }, { "en", "Today's Logs:" }, { "tr", "Bugünkü Geçişler:" }, { "ar", "حركات اليوم:" } } },
                { "PCal_Kiosk_MoreTodayLogsBtn", new Dictionary<string, string> { { "fa", "{0} تردد دیگر امروز" }, { "en", "{0} more logs today" }, { "tr", "Bugün {0} geçiş daha" }, { "ar", "{0} حركات أخرى اليوم" } } },
                                // کلیدهای صفحه بایگانی و مدیریت اسناد قطعی ثبت‌شده
                { "PCal_Archives_NavBtn", new Dictionary<string, string> { { "fa", "اسناد قطعی" }, { "en", "Finalized Records" }, { "tr", "Kesin Belgeler" }, { "ar", "السجلات النهائية" } } },
                { "PCal_Archives_PageTitle", new Dictionary<string, string> { { "fa", "بایگانی اسناد قطعی ثبت نهایی‌شده کارکرد" }, { "en", "Finalized Monthly Timesheet Archives" }, { "tr", "Kesinleşmiş Aylık Puantaj Belgeleri Arşivi" }, { "ar", "أرشيف كشوف الدوام النهائية المعتمدة" } } },
                { "PCal_Archives_FilterAdmin", new Dictionary<string, string> { { "fa", "مدیر ثبت‌کننده سند:" }, { "en", "Approved By Admin:" }, { "tr", "Onaylayan Yönetici:" }, { "ar", "المدير المعتمد:" } } },
                { "PCal_Archives_FilterCalendar", new Dictionary<string, string> { { "fa", "نوع تقویم سند:" }, { "en", "Record Calendar Type:" }, { "tr", "Belge Takvim Türü:" }, { "ar", "نوع تقويم السجل:" } } },
                { "PCal_Archives_OpenDocBtn", new Dictionary<string, string> { { "fa", "باز کردن سند" }, { "en", "Open Record" }, { "tr", "Belgeyi Aç" }, { "ar", "فتح السجل" } } },
                { "PCal_Archives_NoRecords", new Dictionary<string, string> { { "fa", "هیچ سند قطعی ثبت‌شده‌ای مطابق فیلترهای انتخابی یافت نشد." }, { "en", "No finalized records found matching the selected filters." }, { "tr", "Seçilen filtrelere uygun kesinleşmiş belge bulunamadı." }, { "ar", "لم يتم العثور على سجلات نهائية مطابقة للفلاتر المحددة." } } },
                                { "PCal_Archive_AbsenceDeductionLabel", new Dictionary<string, string> { { "fa", "کسر غیبت / مرخصی بدون حقوق:" }, { "en", "Absence / Unpaid Leave Deduction:" }, { "tr", "Devamsızlık / Ücretsiz İzin Kesintisi:" }, { "ar", "خصم الغياب / الإجازة بدون راتب:" } } },

                                { "PCal_Common_YearLabel", new Dictionary<string, string> { { "fa", "سال:" }, { "en", "Year:" }, { "tr", "Yıl:" }, { "ar", "السنة:" } } },
                { "PCal_Common_MonthLabel", new Dictionary<string, string> { { "fa", "ماه:" }, { "en", "Month:" }, { "tr", "Ay:" }, { "ar", "الشهر:" } } },

            };

            if (translations.ContainsKey(key) && translations[key].ContainsKey(CurrentLanguage))
                return translations[key][CurrentLanguage];

            return key;
        }
        // استخراج نام روز هفته منحصراً بر اساس نوع تقویم فعال (شمسی=فارسی، قمری=عربی، میلادی=انگلیسی)
        public string GetDynamicDayName(DateTime? dateTime)
        {
            if (!dateTime.HasValue || dateTime.Value.Year < 1000) return "";
            return GetCalendarDayOfWeekName(dateTime.Value.DayOfWeek);
        }
        // استخراج نام روز هفته بر اساس نوع تقویم انتخاب‌شده و کاملاً مستقل از زبان سیستم
        public string GetCalendarDayOfWeekName(DayOfWeek day)
        {
            if (CalendarType == "Persian")
            {
                return day switch
                {
                    DayOfWeek.Saturday => "شنبه",
                    DayOfWeek.Sunday => "یکشنبه",
                    DayOfWeek.Monday => "دوشنبه",
                    DayOfWeek.Tuesday => "سه‌شنبه",
                    DayOfWeek.Wednesday => "چهارشنبه",
                    DayOfWeek.Thursday => "پنج‌شنبه",
                    DayOfWeek.Friday => "جمعه",
                    _ => ""
                };
            }
            if (CalendarType == "Hijri")
            {
                return day switch
                {
                    DayOfWeek.Saturday => "السبت",
                    DayOfWeek.Sunday => "الأحد",
                    DayOfWeek.Monday => "الاثنين",
                    DayOfWeek.Tuesday => "الثلاثاء",
                    DayOfWeek.Wednesday => "الأربعاء",
                    DayOfWeek.Thursday => "الخميس",
                    DayOfWeek.Friday => "الجمعة",
                    _ => ""
                };
            }
            if (CalendarType == "Turkish")
            {
                return day switch
                {
                    DayOfWeek.Saturday => "Cumartesi",
                    DayOfWeek.Sunday => "Pazar",
                    DayOfWeek.Monday => "Pazartesi",
                    DayOfWeek.Tuesday => "Salı",
                    DayOfWeek.Wednesday => "Çarşamba",
                    DayOfWeek.Thursday => "Perşembe",
                    DayOfWeek.Friday => "Cuma",
                    _ => ""
                };
            }
            return day.ToString();
        }
        // تولید عنوان ماه و سال منحصراً بر اساس نوع تقویم انتخاب‌شده (شمسی، قمری، ترکی یا انگلیسی)
        public string GetDynamicMonthText(int year, int month)
        {
            if (CalendarType == "Persian")
            {
                string[] pMonths = { "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };
                return $"{pMonths[month - 1]} {year}";
            }
            if (CalendarType == "Hijri")
            {
                string[] hMonths = { "محرم", "صفر", "ربيع الأول", "ربيع الثاني", "جمادى الأولى", "جمادى الآخرة", "رجب", "شعبان", "رمضان", "شوال", "ذو القعدة", "ذو الحجة" };
                return $"{hMonths[month - 1]} {year}";
            }
            if (CalendarType == "Turkish")
            {
                string[] trMonths = { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };
                return $"{trMonths[month - 1]} {year}";
            }

            DateTime dt = new DateTime(year, month, 1);
            return dt.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        }


        // تولید لیست سال‌های قابل انتخاب در فرم ثبت دستی بر اساس نوع تقویم
        public List<string> GetFormYears()
        {
            if (CalendarType == "Persian")
                return new List<string> { "1404", "1405", "1406", "1407" };

            if (CalendarType == "Hijri")
                return new List<string> { "1447", "1448", "1449", "1450" };

            return new List<string> { "2025", "2026", "2027", "2028" };
        }

        // تولید لیست ۱۲ ماه سال برای سلکتورها منحصراً بر اساس نوع تقویم انتخاب‌شده
        public List<KeyValuePair<string, string>> GetFormMonths()
        {
            var list = new List<KeyValuePair<string, string>>();

            if (CalendarType == "Persian")
            {
                string[] pMonths = { "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };
                for (int i = 1; i <= 12; i++)
                    list.Add(new KeyValuePair<string, string>(i.ToString("D2"), pMonths[i - 1]));
            }
            else if (CalendarType == "Hijri")
            {
                string[] hMonths = { "محرم", "صفر", "ربيع الأول", "ربيع الثاني", "جمادى الأولى", "جمادى الآخرة", "رجب", "شعبان", "رمضان", "شوال", "ذو القعدة", "ذو الحجة" };
                for (int i = 1; i <= 12; i++)
                    list.Add(new KeyValuePair<string, string>(i.ToString("D2"), hMonths[i - 1]));
            }
            else if (CalendarType == "Turkish")
            {
                string[] trMonths = { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };
                for (int i = 1; i <= 12; i++)
                    list.Add(new KeyValuePair<string, string>(i.ToString("D2"), trMonths[i - 1]));
            }
            else
            {
                string[] eMonths = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
                for (int i = 1; i <= 12; i++)
                    list.Add(new KeyValuePair<string, string>(i.ToString("D2"), eMonths[i - 1]));
            }
            return list;
        }




        // تبدیل تاریخ میلادی دیتابیس به رشته تاریخ شمسی، قمری یا میلادی بر اساس تنظیمات فعال محافظت در برابر تاریخ‌های تهی یا 0001/01/01      
        public string GetDynamicFormattedDate(DateTime? dateTime)
        {
            // جلوگیری از خطای تقویم در صورت تهی بودن تاریخ یا ثبت تاریخ پیش‌فرض 0001/01/01
            if (!dateTime.HasValue || dateTime.Value.Year < 1000) return "-";
            DateTime date = dateTime.Value;

            if (CalendarType == "Persian")
            {
                PersianCalendar pc = new PersianCalendar();
                return $"{pc.GetYear(date)}/{pc.GetMonth(date):D2}/{pc.GetDayOfMonth(date):D2}";
            }
            if (CalendarType == "Hijri")
            {
                HijriCalendar hc = new HijriCalendar();
                return $"{hc.GetYear(date)}/{hc.GetMonth(date):D2}/{hc.GetDayOfMonth(date):D2}";
            }
            return date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
        }     

        // همگام‌سازی فیلدهای سال، ماه و روز فرم ثبت دستی با تاریخ انتخاب‌شده در هر سه تقویم
        public void SyncFormCalendarFields(DateTime inDt, DateTime outDt)
        {
            if (CalendarType == "Persian")
            {
                PersianCalendar pc = new PersianCalendar();
                ManualInYear = pc.GetYear(inDt).ToString();
                ManualInMonth = pc.GetMonth(inDt).ToString("D2");
                ManualInDay = pc.GetDayOfMonth(inDt).ToString("D2");
                ManualOutYear = pc.GetYear(outDt).ToString();
                ManualOutMonth = pc.GetMonth(outDt).ToString("D2");
                ManualOutDay = pc.GetDayOfMonth(outDt).ToString("D2");
            }
            else if (CalendarType == "Hijri")
            {
                HijriCalendar hc = new HijriCalendar();
                ManualInYear = hc.GetYear(inDt).ToString();
                ManualInMonth = hc.GetMonth(inDt).ToString("D2");
                ManualInDay = hc.GetDayOfMonth(inDt).ToString("D2");
                ManualOutYear = hc.GetYear(outDt).ToString();
                ManualOutMonth = hc.GetMonth(outDt).ToString("D2");
                ManualOutDay = hc.GetDayOfMonth(outDt).ToString("D2");
            }
            else
            {
                ManualInYear = inDt.Year.ToString();
                ManualInMonth = inDt.Month.ToString("D2");
                ManualInDay = inDt.Day.ToString("D2");
                ManualOutYear = outDt.Year.ToString();
                ManualOutMonth = outDt.Month.ToString("D2");
                ManualOutDay = outDt.Day.ToString("D2");
            }
        }

        // تبدیل مقادیر سال، ماه و روز انتخاب‌شده در فرم به شیء استاندارد DateTime میلادی جهت ذخیره در دیتابیس
        public DateTime ParseFormFieldsToDateTime(string year, string month, string day, string timeStr)
        {
            int y = int.Parse(year);
            int m = int.Parse(month);
            int maxDays = GetDaysInMonthDynamic(year, month);
            int d = Math.Clamp(int.Parse(day), 1, maxDays);
            var timeParts = timeStr.Split(':');
            int hour = int.Parse(timeParts[0]);
            int minute = int.Parse(timeParts[1]);

            if (CalendarType == "Persian")
            {
                PersianCalendar pc = new PersianCalendar();
                return pc.ToDateTime(y, m, d, hour, minute, 0, 0);
            }
            if (CalendarType == "Hijri")
            {
                HijriCalendar hc = new HijriCalendar();
                return hc.ToDateTime(y, m, d, hour, minute, 0, 0);
            }
            return new DateTime(y, m, d, hour, minute, 0);
        }
        // محاسبه تعداد روزهای واقعی ماه انتخاب‌شده بر اساس تقویم فعال سیستم (۲۸، ۲۹، ۳۰ یا ۳۱ روز)
        public int GetDaysInMonthDynamic(string yearStr, string monthStr)
        {
            try
            {
                int y = int.Parse(yearStr);
                int m = int.Parse(monthStr);

                if (CalendarType == "Persian")
                    return new PersianCalendar().GetDaysInMonth(y, m);

                if (CalendarType == "Hijri")
                    return new HijriCalendar().GetDaysInMonth(y, m);

                return DateTime.DaysInMonth(y, m);
            }
            catch
            {
                return 30;
            }
        }

        // استخراج نام روز هفته برای یک روز مشخص در سال و ماه انتخاب‌شده بر اساس تقویم و زبان فعال
        public string GetDayNameForMonthDay(string yearStr, string monthStr, int dayNumber)
        {
            try
            {
                int maxDays = GetDaysInMonthDynamic(yearStr, monthStr);
                int safeDay = Math.Clamp(dayNumber, 1, maxDays);
                DateTime dt = ParseFormFieldsToDateTime(yearStr, monthStr, safeDay.ToString("D2"), "12:00");
                return GetDynamicDayName(dt);
            }
            catch
            {
                return string.Empty;
            }
        }

    }
}
