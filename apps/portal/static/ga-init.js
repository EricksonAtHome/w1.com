// Google Analytics start-up for products that use it; the measurement id comes from the script tag (no inline script).
(function () {
  var s = document.currentScript;
  var id = s && s.getAttribute('data-id');
  if (!id) return;
  window.dataLayer = window.dataLayer || [];
  function gtag() { window.dataLayer.push(arguments); }
  window.gtag = gtag;
  gtag('js', new Date());
  gtag('config', id, { anonymize_ip: true });
})();
