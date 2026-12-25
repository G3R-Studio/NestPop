mergeInto(LibraryManager.library, {
  NestPopFrameQuality: function(fps,p95,slow,target) {
    if (typeof window.nestPopFrameQuality === 'function') window.nestPopFrameQuality(fps,p95,slow,target);
  },
  NestPopMenuReady: function() {
    if (typeof window.nestPopMenuReady === 'function') window.nestPopMenuReady();
  }
});
