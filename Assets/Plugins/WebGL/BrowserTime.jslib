mergeInto(LibraryManager.library, {
  // Minutes to add to UTC to get the browser's local time (Thailand = +420).
  BrowserUtcOffsetMinutes: function () {
    return -new Date().getTimezoneOffset();
  },
});
