mergeInto(LibraryManager.library, {
  NestPopWasmHeapBytes: function() {
    return typeof HEAPU8 !== 'undefined' ? HEAPU8.buffer.byteLength : -1;
  },
  NestPopMenuReady: function() {
    if (typeof window.nestPopMenuReady === 'function') window.nestPopMenuReady();
  }
});
