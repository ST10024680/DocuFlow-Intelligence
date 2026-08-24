(function () {
  if (window.__ricohRefinementLoaded) return;
  window.__ricohRefinementLoaded = true;

  function ready(callback) {
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', callback);
    else callback();
  }

  ready(function () {
    var path = (window.location.pathname || '').toLowerCase();
    var body = document.body;
    if (!body) return;

    var isDashboard = body.classList.contains('dashboard-page') || path === '/dashboard' || path.indexOf('/dashboard/index') === 0;
    var isLogin = path.indexOf('/account/login') === 0;
    var isPrinter = path.indexOf('/account/printer') === 0;
    var spotlightPage = isDashboard || isLogin || isPrinter;

    if (isDashboard) body.classList.add('dashboard-page');
    if (isLogin) body.classList.add('login-page');
    if (isPrinter) body.classList.add('printer-page');

    if (spotlightPage) {
      body.classList.add('ricoh-spotlight-enabled');

      if (!body.getAttribute('data-theme')) {
        try {
          var savedTheme = localStorage.getItem('ricoh-theme');
          body.setAttribute('data-theme', savedTheme === 'light' ? 'light' : 'dark');
        } catch (error) {
          body.setAttribute('data-theme', 'dark');
        }
      }

      var glow = document.querySelector('.ricoh-pointer-spotlight');
      if (!glow) {
        glow = document.createElement('div');
        glow.className = 'ricoh-pointer-spotlight';
        glow.setAttribute('aria-hidden', 'true');
        body.appendChild(glow);
      }

      var raf = 0;
      function setPointer(x, y) {
        document.documentElement.style.setProperty('--ricoh-pointer-x', x + 'px');
        document.documentElement.style.setProperty('--ricoh-pointer-y', y + 'px');
      }
      setPointer(window.innerWidth * 0.5, window.innerHeight * 0.28);

      function handlePointer(event) {
        if (raf) return;
        raf = window.requestAnimationFrame(function () {
          setPointer(event.clientX, event.clientY);
          raf = 0;
        });
      }

      window.addEventListener('pointermove', handlePointer, { passive: true });
      window.addEventListener('mousemove', handlePointer, { passive: true });
    }


    function bindNavigationFallback() {
      var navToggle = document.getElementById('navToggle');
      var navMenu = document.getElementById('navMenu');
      var profileMenuToggle = document.getElementById('profileMenuToggle');
      var profileMenu = document.getElementById('profileMenu');

      if (navToggle && navMenu && !navToggle.dataset.ricohNavBound) {
        navToggle.dataset.ricohNavBound = 'true';
        navToggle.addEventListener('click', function (event) {
          event.preventDefault();
          event.stopPropagation();
          navMenu.classList.toggle('show');
        });
        navMenu.addEventListener('click', function (event) {
          var link = event.target && event.target.closest ? event.target.closest('a') : null;
          if (link) navMenu.classList.remove('show');
        });
        document.addEventListener('click', function (event) {
          if (!navMenu.contains(event.target) && !navToggle.contains(event.target)) {
            navMenu.classList.remove('show');
          }
        });
      }

      if (profileMenuToggle && profileMenu && !profileMenuToggle.dataset.ricohProfileBound) {
        profileMenuToggle.dataset.ricohProfileBound = 'true';
        profileMenuToggle.addEventListener('click', function (event) {
          event.preventDefault();
          event.stopPropagation();
          var expanded = profileMenuToggle.getAttribute('aria-expanded') === 'true';
          profileMenuToggle.setAttribute('aria-expanded', expanded ? 'false' : 'true');
          profileMenu.classList.toggle('show', !expanded);
        });
        document.addEventListener('click', function (event) {
          if (!profileMenu.contains(event.target) && !profileMenuToggle.contains(event.target)) {
            profileMenu.classList.remove('show');
            profileMenuToggle.setAttribute('aria-expanded', 'false');
          }
        });
      }
    }

    bindNavigationFallback();

    // Tiny motion lift for premium feel, kept conservative so page logic is untouched.
    var revealItems = Array.prototype.slice.call(document.querySelectorAll('.feedback-card, .chat-card, .profile-card, .payment-card, .history-item, .stat-card, .metadata-card'));
    revealItems.forEach(function (item, index) {
      if (item.dataset.ricohRefined) return;
      item.dataset.ricohRefined = 'true';
      item.style.animationDelay = Math.min(index * 45, 360) + 'ms';
    });
  });
})();


/* QA hotfix 2026-07-06c: independent spotlight + navbar/profile event capture. */
(function () {
  function getPageFlags() {
    var path = (window.location.pathname || '').toLowerCase();
    return {
      dashboard: document.body && (document.body.classList.contains('dashboard-page') || path === '/dashboard' || path.indexOf('/dashboard/index') === 0),
      login: path.indexOf('/account/login') === 0,
      printer: path.indexOf('/account/printer') === 0
    };
  }

  function ensureSpotlight() {
    if (!document.body) return;
    var flags = getPageFlags();
    if (!flags.dashboard && !flags.login && !flags.printer) return;

    document.body.classList.add('ricoh-spotlight-enabled');
    if (flags.dashboard) document.body.classList.add('dashboard-page');
    if (flags.login) document.body.classList.add('login-page');
    if (flags.printer) document.body.classList.add('printer-page');

    var theme = document.documentElement.getAttribute('data-theme') || document.body.getAttribute('data-theme');
    if (!theme) {
      try { theme = localStorage.getItem('ricoh-theme') || 'dark'; } catch { theme = 'dark'; }
    }
    document.body.setAttribute('data-theme', theme === 'light' ? 'light' : 'dark');

    var glow = document.querySelector('.ricoh-pointer-spotlight');
    if (!glow) {
      glow = document.createElement('div');
      glow.className = 'ricoh-pointer-spotlight';
      glow.setAttribute('aria-hidden', 'true');
      document.body.insertBefore(glow, document.body.firstChild);
    }

    function setPointer(x, y) {
      document.documentElement.style.setProperty('--ricoh-pointer-x', Math.round(x) + 'px');
      document.documentElement.style.setProperty('--ricoh-pointer-y', Math.round(y) + 'px');
      document.body.style.setProperty('--ricoh-pointer-x', Math.round(x) + 'px');
      document.body.style.setProperty('--ricoh-pointer-y', Math.round(y) + 'px');
    }

    if (!window.__ricohSpotlightFallbackBound) {
      window.__ricohSpotlightFallbackBound = true;
      setPointer(window.innerWidth * 0.5, window.innerHeight * 0.28);
      var raf = 0;
      var move = function (event) {
        var point = event.touches && event.touches.length ? event.touches[0] : event;
        if (!point) return;
        if (raf) cancelAnimationFrame(raf);
        raf = requestAnimationFrame(function () {
          setPointer(point.clientX || window.innerWidth * 0.5, point.clientY || window.innerHeight * 0.28);
          raf = 0;
        });
      };
      window.addEventListener('pointermove', move, { passive: true });
      window.addEventListener('mousemove', move, { passive: true });
      window.addEventListener('touchmove', move, { passive: true });
      window.addEventListener('resize', function () { setPointer(window.innerWidth * 0.5, window.innerHeight * 0.28); }, { passive: true });
    }
  }

  function closeProfileMenus(except) {
    document.querySelectorAll('.profile-menu.show').forEach(function (menu) {
      if (menu !== except) menu.classList.remove('show');
    });
    document.querySelectorAll('.nav-profile.force-open').forEach(function (profile) {
      var menu = profile.querySelector('.profile-menu');
      if (menu !== except) profile.classList.remove('force-open');
    });
    document.querySelectorAll('.profile-menu-toggle[aria-expanded="true"]').forEach(function (toggle) {
      var profile = toggle.closest('.nav-profile');
      var menu = profile ? profile.querySelector('.profile-menu') : document.getElementById('profileMenu');
      if (menu !== except) toggle.setAttribute('aria-expanded', 'false');
    });
  }

  function bindNavbarCapture() {
    if (window.__ricohNavbarCaptureBound) return;
    window.__ricohNavbarCaptureBound = true;

    document.addEventListener('click', function (event) {
      var profileToggle = event.target && event.target.closest ? event.target.closest('.profile-menu-toggle') : null;
      if (profileToggle) {
        event.preventDefault();
        event.stopPropagation();
        var profile = profileToggle.closest('.nav-profile');
        var menu = profile ? profile.querySelector('.profile-menu') : document.getElementById('profileMenu');
        if (!menu) return;
        var shouldOpen = !menu.classList.contains('show');
        closeProfileMenus(menu);
        menu.classList.toggle('show', shouldOpen);
        if (profile) profile.classList.toggle('force-open', shouldOpen);
        profileToggle.setAttribute('aria-expanded', shouldOpen ? 'true' : 'false');
        return;
      }

      var navToggle = event.target && event.target.closest ? event.target.closest('#navToggle, .nav-toggle') : null;
      if (navToggle) {
        event.preventDefault();
        event.stopPropagation();
        var menu = document.getElementById('navMenu') || document.querySelector('.nav-links');
        if (menu) menu.classList.toggle('show');
        return;
      }

      var insideProfile = event.target && event.target.closest ? event.target.closest('.nav-profile') : null;
      if (!insideProfile) closeProfileMenus(null);
    }, true);
  }

  function boot() {
    ensureSpotlight();
    bindNavbarCapture();
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', boot);
  else boot();
  window.addEventListener('pageshow', boot);
  setTimeout(boot, 300);
})();
