// پایش ردیف‌های اعلان خوانده‌نشده هنگام اسکرول و ارسال شناسه به Blazor پس از دیده شدن
window.observeUnreadNotifications = function (dotNetHelper) {
    const rows = document.querySelectorAll('.unread-log-observer');
    if (!rows || rows.length === 0) return;

    const observer = new IntersectionObserver((entries, obs) => {
        entries.forEach(entry => {
            if (entry.isIntersecting) {
                const row = entry.target;
                const logId = parseInt(row.getAttribute('data-log-id'));
                obs.unobserve(row);

                // مکث کوتاه جهت اطمینان از دیده شدن ردیف توسط کاربر و ثبت در سرور
                setTimeout(() => {
                    if (logId > 0) {
                        dotNetHelper.invokeMethodAsync('OnNotificationRowSeen', logId);
                    }
                }, 800);
            }
        });
    }, { threshold: 0.6 });

    rows.forEach(r => observer.observe(r));
};
