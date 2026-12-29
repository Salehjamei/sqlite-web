window.initDropletPhysics = function (dotNetHelper) {
    const dock = document.getElementById('dropletDockEl');
    const tab = document.getElementById('dropletTabEl');
    if (!dock || !tab) return;

    // تنظیم پویای مختصات قطره نسبت به لبه داخلی اسکرول‌بار در هر سمت و با هر زبانی
    function syncDockEdgeWithScrollbar() {
        const clientW = document.documentElement.clientWidth;
        const innerW = window.innerWidth;
        const scrollbarWidth = Math.max(0, innerW - clientW);

        // تشخیص اینکه اسکرول‌بار مرورگر در سمت چپ قرار دارد یا راست
        const htmlDir = (document.documentElement.getAttribute('dir') || document.body.getAttribute('dir') || getComputedStyle(document.documentElement).direction || 'ltr').toLowerCase();
        const isScrollbarOnLeft = scrollbarWidth > 0 && htmlDir === 'rtl' && document.documentElement.getBoundingClientRect().left >= scrollbarWidth - 1;

        const leftMargin = (isScrollbarOnLeft ? scrollbarWidth : 0) + 4;
        const rightEdgeX = clientW + (isScrollbarOnLeft ? scrollbarWidth : 0) - 40;

        const isRight = dock.classList.contains('pos-top-right') || dock.classList.contains('pos-bottom-right');
        dock.style.left = (isRight ? Math.max(4, rightEdgeX) : leftMargin) + 'px';
    }

    syncDockEdgeWithScrollbar();

    if (tab.dataset.bound === '1') return;
    tab.dataset.bound = '1';

    // پایش مداوم تغییر ارتفاع محتوا، ظهور/حذف اسکرول‌بار و تغییر جهت صفحه
    window.addEventListener('resize', syncDockEdgeWithScrollbar);
    const resizeObs = new ResizeObserver(() => syncDockEdgeWithScrollbar());
    resizeObs.observe(document.documentElement);
    resizeObs.observe(document.body);

    let startX = 0, startY = 0, dx = 0, dy = 0, isDragging = false, moved = false;
    let pendingImpactDir = null;

    // ساخت یک ذره قطره درخشان با حرکت فیزیکی Web Animations API
    function createSplashParticle(x, y, vx, vy, size, duration) {
        const p = document.createElement('div');
        p.style.position = 'fixed';
        p.style.left = (x - size / 2) + 'px';
        p.style.top = (y - size / 2) + 'px';
        p.style.width = size + 'px';
        p.style.height = size + 'px';
        p.style.borderRadius = '50%';
        p.style.background = 'radial-gradient(circle at 30% 30%, #ffffff 10%, #7dd3fc 60%, #0284c7 100%)';
        p.style.boxShadow = '0 0 6px rgba(56, 189, 248, 0.85)';
        p.style.pointerEvents = 'none';
        p.style.zIndex = '999999';
        document.body.appendChild(p);

        p.animate([
            { transform: 'translate(0px, 0px) scale(1)', opacity: 1 },
            { transform: `translate(${vx * 0.65}px, ${vy * 0.65}px) scale(0.85)`, opacity: 0.9, offset: 0.5 },
            { transform: `translate(${vx}px, ${vy + 14}px) scale(0.15)`, opacity: 0 }
        ], {
            duration: duration,
            easing: 'cubic-bezier(0.16, 1, 0.3, 1)',
            fill: 'forwards'
        }).onfinish = () => p.remove();
    }

    // ساخت موج آب در نقطه برخورد به دیواره
    function createWallRipple(x, y, pushX, pushY) {
        const r = document.createElement('div');
        r.style.position = 'fixed';
        r.style.left = (x - 18) + 'px';
        r.style.top = (y - 18) + 'px';
        r.style.width = '36px';
        r.style.height = '36px';
        r.style.borderRadius = '50%';
        r.style.border = '2.5px solid rgba(125, 211, 252, 0.95)';
        r.style.boxShadow = '0 0 12px rgba(56, 189, 248, 0.65)';
        r.style.pointerEvents = 'none';
        r.style.zIndex = '999998';
        document.body.appendChild(r);

        r.animate([
            { transform: 'translate(0px, 0px) scale(0.35)', opacity: 1 },
            { transform: `translate(${pushX}px, ${pushY}px) scale(2.7)`, opacity: 0 }
        ], {
            duration: 650,
            easing: 'cubic-bezier(0.16, 1, 0.3, 1)',
            fill: 'forwards'
        }).onfinish = () => r.remove();
    }

    // موج و پاشش ظریف در لحظه لمس اولیه قطره
    function triggerTouchSplash() {
        const rect = tab.getBoundingClientRect();
        const cx = rect.left + rect.width / 2;
        const cy = rect.top + rect.height / 2;

        createWallRipple(cx, cy, 0, 0);

        for (let i = 0; i < 6; i++) {
            const angle = (Math.PI * 2 * i) / 6 + (Math.random() * 0.3);
            const dist = 20 + Math.random() * 16;
            createSplashParticle(cx, cy, Math.cos(angle) * dist, Math.sin(angle) * dist, 4 + Math.random() * 3, 520);
        }
    }

    // برخورد واقعی به دیواره: موج از سمت دیوار شروع شده و ۱۰ قطره به سمت مخالف پاشیده می‌شوند
    function triggerWallCollision(dir) {
        const rect = tab.getBoundingClientRect();
        const cx = rect.left + rect.width / 2;
        const cy = rect.top + rect.height / 2;

        let wallX = cx, wallY = cy, pushX = 0, pushY = 0, baseAngle = 0;
        let squashClass = 'impact-wall-x';

        if (dir === 'left') {
            wallX = rect.left;
            pushX = 24;
            baseAngle = 0; // پاشش به راست
            squashClass = 'impact-wall-x';
        } else if (dir === 'right') {
            wallX = rect.right;
            pushX = -24;
            baseAngle = Math.PI; // پاشش به چپ
            squashClass = 'impact-wall-x';
        } else if (dir === 'top') {
            wallY = rect.top;
            pushY = 24;
            baseAngle = Math.PI / 2; // پاشش به پایین
            squashClass = 'impact-wall-y';
        } else if (dir === 'bottom') {
            wallY = rect.bottom;
            pushY = -24;
            baseAngle = -Math.PI / 2; // پاشش به بالا
            squashClass = 'impact-wall-y';
        }

        // ۱. شروع موج از لبه دیواره به سمت داخل صفحه
        createWallRipple(wallX, wallY, pushX, pushY);

        // ۲. پهن شدن قطره متناسب با دیوار افقی یا عمودی و بازگشت به حالت اولیه
        tab.classList.remove('impact-wall-x', 'impact-wall-y');
        void tab.offsetWidth;
        tab.classList.add(squashClass);

        // ۳. پاشش ۱۰ قطره ریز با اندازه‌های متفاوت به سمت مخالف دیوار برخورد
        for (let i = 0; i < 10; i++) {
            const spread = (Math.random() - 0.5) * (Math.PI * 0.85);
            const finalAngle = baseAngle + spread;
            const distance = 32 + Math.random() * 44;
            const size = 4 + Math.random() * 5;
            createSplashParticle(cx, cy, Math.cos(finalAngle) * distance, Math.sin(finalAngle) * distance, size, 680);
        }
    }

    dock.addEventListener('transitionend', (e) => {
        if ((e.propertyName === 'left' || e.propertyName === 'top') && pendingImpactDir) {
            const dir = pendingImpactDir;
            pendingImpactDir = null;
            triggerWallCollision(dir);
        }
    });

    tab.addEventListener('pointerdown', (e) => {
        isDragging = true;
        moved = false;
        startX = e.clientX;
        startY = e.clientY;
        dx = 0;
        dy = 0;
        dock.classList.add('dragging-active');
        tab.classList.add('stretching');
        triggerTouchSplash();
        try { tab.setPointerCapture(e.pointerId); } catch { }
    });

    tab.addEventListener('pointermove', (e) => {
        if (!isDragging) return;
        dx = e.clientX - startX;
        dy = e.clientY - startY;
        if (Math.abs(dx) > 5 || Math.abs(dy) > 5) moved = true;
        dock.style.transform = `translate(${dx * 0.55}px, ${dy * 0.55}px)`;
    });

    function finishDrag(e) {
        if (!isDragging) return;
        isDragging = false;
        try { tab.releasePointerCapture(e.pointerId); } catch { }
        dock.classList.remove('dragging-active');
        tab.classList.remove('stretching');
        dock.style.transform = '';

        if (!moved) {
            if (dotNetHelper) {
                dotNetHelper.invokeMethodAsync('OnDropletClickedFromJs').catch(() => { });
            }
            return;
        }

        const isRight = dock.classList.contains('pos-top-right') || dock.classList.contains('pos-bottom-right');
        const isTop = dock.classList.contains('pos-top-right') || dock.classList.contains('pos-top-left');

        let nextRight = isRight;
        let nextTop = isTop;
        let impactWall = null;

        if (dx < -30 && isRight) { nextRight = false; impactWall = 'left'; }
        else if (dx > 30 && !isRight) { nextRight = true; impactWall = 'right'; }

        if (dy > 35 && isTop) { nextTop = false; impactWall = 'bottom'; }
        else if (dy < -35 && !isTop) { nextTop = true; impactWall = 'top'; }

        if (!impactWall) return;

        const newPos = (nextTop ? 'pos-top-' : 'pos-bottom-') + (nextRight ? 'right' : 'left');
        pendingImpactDir = impactWall;

        dock.classList.remove('pos-top-right', 'pos-top-left', 'pos-bottom-right', 'pos-bottom-left');
        dock.classList.add(newPos);

        if (dotNetHelper) {
            dotNetHelper.invokeMethodAsync('OnDropletSnappedFromJs', newPos).catch(() => { });
        }
    }

    tab.addEventListener('pointerup', finishDrag);
    tab.addEventListener('pointercancel', finishDrag);
};
