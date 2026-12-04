(function () {
  var root = document.documentElement;

  var t = document.getElementById('themeToggle');
  if (t) t.addEventListener('click', function () {
    var next = root.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
    root.setAttribute('data-bs-theme', next);
    try { localStorage.setItem('theme', next); } catch (e) {}
    if (window.Chart || document.querySelector('canvas')) location.reload(); // redraw charts with the new colours
  });

  var m = document.getElementById('menuToggle');
  if (m) m.addEventListener('click', function () {
    document.getElementById('sidebar').classList.toggle('open');
  });

  function fmt(d) {
    return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
  }
  document.querySelectorAll('[data-range]').forEach(function (b) {
    b.addEventListener('click', function () {
      var now = new Date(), from, to = now;
      switch (b.getAttribute('data-range')) {
        case 'today': from = now; break;
        case 'week': from = new Date(now.getFullYear(), now.getMonth(), now.getDate() - 6); break;
        case 'month': from = new Date(now.getFullYear(), now.getMonth(), 1); break;
        case 'lastmonth':
          from = new Date(now.getFullYear(), now.getMonth() - 1, 1);
          to = new Date(now.getFullYear(), now.getMonth(), 0); break;
      }
      document.getElementById('From').value = fmt(from);
      document.getElementById('To').value = fmt(to);
      var all = document.getElementById('AllDates'); if (all) all.checked = false;
    });
  });
})();
