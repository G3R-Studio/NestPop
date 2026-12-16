mergeInto(LibraryManager.library, {
  NestPopMenuReady: function() {
    if (typeof window.nestPopMenuReady === 'function') window.nestPopMenuReady();
  }
});
