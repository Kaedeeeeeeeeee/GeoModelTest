mergeInto(LibraryManager.library, {
  GeoModel_LogicalProcessors: function () {
    return (window.GeoModelPerformance || {}).logicalProcessors || navigator.hardwareConcurrency || 0;
  },
  GeoModel_DeviceMemoryMb: function () {
    return (window.GeoModelPerformance || {}).memoryMb || 0;
  },
  GeoModel_WebGLRenderer: function () {
    var renderer = '';
    try {
      var ext = GLctx.getExtension('WEBGL_debug_renderer_info');
      if (ext) renderer = GLctx.getParameter(ext.UNMASKED_RENDERER_WEBGL) || '';
    } catch (e) {}
    var size = lengthBytesUTF8(renderer) + 1;
    var ptr = _malloc(size);
    stringToUTF8(renderer, ptr, size);
    return ptr;
  },
  GeoModel_IsPerformanceSampleEligible: function () {
    var overlay = document.getElementById('orientation-overlay');
    return !document.hidden && !(overlay && overlay.classList.contains('is-visible')) ? 1 : 0;
  },
  GeoModel_SetRenderResolution: function (width, height, quality, manual) {
    if (window.GeoModelPerformance) {
      window.GeoModelPerformance.setResolution(width, height);
      window.GeoModelPerformance.quality = quality;
      window.GeoModelPerformance.manual = manual !== 0;
    }
  },
  GeoModel_Vibrate: function (milliseconds) {
    try {
      if (navigator.vibrate) navigator.vibrate(milliseconds);
    } catch (e) {}
  }
});
