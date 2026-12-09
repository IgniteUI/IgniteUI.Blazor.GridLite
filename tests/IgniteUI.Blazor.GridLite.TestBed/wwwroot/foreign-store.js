// Stands in for another Ignite UI package: writes to the shared script store directly, before GridLite loads.
(globalThis[Symbol.for('igniteui.blazor.scripts.v1')] ??= {
  scripts: new Map(),
  events: new EventTarget(),
}).scripts.set('foreign.idHeader', {
  shouldCall: true,
  func:
    () =>
    ({ column }) =>
      `#${column.header}`,
});
