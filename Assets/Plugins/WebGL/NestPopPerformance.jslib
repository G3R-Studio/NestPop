mergeInto(LibraryManager.library, {
  NestPopWasmHeapBytes: function() {
    return typeof HEAPU8 !== 'undefined' ? HEAPU8.buffer.byteLength : -1;
  },
  NestPopGraphicsInfo: function() {
    var gl = typeof GLctx !== 'undefined' ? GLctx : null;
    if (!gl) { console.info('[NestPop Graphics] Active context unavailable'); return; }
    var formats = Array.from(gl.getParameter(gl.COMPRESSED_TEXTURE_FORMATS) || []);
    var etc = gl.getExtension('WEBGL_compressed_texture_etc');
    formats = Array.from(gl.getParameter(gl.COMPRESSED_TEXTURE_FORMATS) || []);
    console.info('[NestPop Graphics]', JSON.stringify({
      version: gl.getParameter(gl.VERSION),
      etcExtension: !!etc,
      etc2SrgbAlphaAdvertised: formats.indexOf(0x9279) !== -1,
      etc2RgbaAdvertised: formats.indexOf(0x9278) !== -1,
      astcExtension: (gl.getSupportedExtensions() || []).indexOf('WEBGL_compressed_texture_astc') !== -1,
      maxTextureSize: gl.getParameter(gl.MAX_TEXTURE_SIZE),
      drawingBuffer: [gl.drawingBufferWidth, gl.drawingBufferHeight],
      devicePixelRatio: window.devicePixelRatio || 1
    }));
  },
  NestPopFrameQuality: function(fps,p95,slow) {
    if (typeof window.nestPopFrameQuality === 'function') window.nestPopFrameQuality(fps,p95,slow);
  },
  NestPopMenuReady: function() {
    if (typeof window.nestPopMenuReady === 'function') window.nestPopMenuReady();
  }
});
