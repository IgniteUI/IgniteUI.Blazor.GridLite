/** lit-html's template tag, the same instance the grid renders with. */
export declare const html: (strings: TemplateStringsArray, ...values: unknown[]) => unknown;

/**
 * Registers a function under a name that `*Script` parameters refer to.
 * With `shouldCall`, the function is called when a parameter resolves the name, and its return value is the script.
 * A name registered, or registered again, after a grid parameter names it applies to that grid then.
 */
export declare function registerScript(name: string, func: Function, shouldCall?: boolean): void;

/** Removes a registered name. */
export declare function removeScript(name: string): void;

/** Identifies a registered icon by its name and the collection it belongs to. */
export interface IconMeta {
  name: string;
  collection: string;
}

/** Options for registering an SVG icon. */
export interface RegisterIconOptions {
  /** The collection to register the icon in. Defaults to `'default'`. */
  collection?: string;
  /** Whether to strip the SVG's `<title>` and `<desc>`, which show as a native tooltip. Defaults to `false`. */
  stripMeta?: boolean;
}

/** Registers an icon fetched from a URL, for every Ignite UI icon on the page. Resolves once it is registered. */
export declare function registerIcon(
  name: string,
  url: string,
  collectionOrOptions?: string | RegisterIconOptions,
): Promise<void>;

/** Registers an icon from SVG text, for every Ignite UI icon on the page. Resolves once it is registered. */
export declare function registerIconFromText(
  name: string,
  iconText: string,
  collectionOrOptions?: string | RegisterIconOptions,
): Promise<void>;

/** Points an icon name at another registered icon, for every Ignite UI icon on the page. Resolves once it is set. */
export declare function setIconRef(name: string, collection: string, icon: IconMeta): Promise<void>;

/** Design system whose styles the components use. */
export type Theme = 'material' | 'bootstrap' | 'indigo' | 'fluent';

/** Color scheme of a theme. */
export type ThemeVariant = 'light' | 'dark';

/**
 * Sets the theme and variant whose structural styles every Ignite UI component on the page uses.
 * It does not swap the theme stylesheet, which holds the palette. `variant` defaults to `'light'`.
 */
export declare function configureTheme(theme: Theme, variant?: ThemeVariant): void;
