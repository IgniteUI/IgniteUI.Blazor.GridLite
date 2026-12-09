/** lit-html's template tag, the same instance the grid renders with. */
export declare const html: (strings: TemplateStringsArray, ...values: unknown[]) => unknown;

/**
 * Registers a function under a name that `*Script` parameters refer to.
 * With `shouldCall`, the function is called when a parameter resolves the name, and its return value is the script.
 * A name registered, or registered again, after a grid parameter names it applies to that grid then.
 */
export declare function registerScript(name: string, func: Function, shouldCall?: boolean): void;

/** Removes a registered name. Grids keep a function they already resolved. */
export declare function removeScript(name: string): void;
