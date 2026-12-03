(function () {
  var el = document.getElementById('health');
  var text = document.getElementById('health-text');
  fetch('/health/ready', { cache: 'no-store' })
    .then(function (r) { return r.json(); })
    .then(function (h) {
      var ok = h.status === 'Healthy';
      el.classList.add(ok ? 'ok' : 'bad');
      text.textContent = (ok ? 'System healthy · النظام يعمل' : 'Degraded · أداء منخفض') + ' — ' +
        h.components.map(function (c) { return c.name + ': ' + c.status; }).join(' · ');
    })
    .catch(function () { el.classList.add('bad'); text.textContent = 'Health endpoint unreachable · تعذر الوصول'; });
})();
