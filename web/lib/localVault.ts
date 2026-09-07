const CART_KEY = "infinity.cart";
const WISHLIST_KEY = "infinity.wishlist";

function read(key: string): string[] {
  if (typeof window === "undefined") return [];
  try {
    const raw = window.localStorage.getItem(key);
    if (!raw) return [];
    const parsed = JSON.parse(raw) as unknown;
    return Array.isArray(parsed) ? parsed.filter((item) => typeof item === "string") : [];
  } catch {
    return [];
  }
}

function write(key: string, slugs: string[]) {
  window.localStorage.setItem(key, JSON.stringify(Array.from(new Set(slugs))));
}

export const localVault = {
  cart: {
    list: () => read(CART_KEY),
    has: (slug: string) => read(CART_KEY).includes(slug),
    add: (slug: string) => write(CART_KEY, [...read(CART_KEY), slug]),
    remove: (slug: string) => write(CART_KEY, read(CART_KEY).filter((item) => item !== slug)),
    clear: () => write(CART_KEY, []),
  },
  wishlist: {
    list: () => read(WISHLIST_KEY),
    has: (slug: string) => read(WISHLIST_KEY).includes(slug),
    toggle: (slug: string) => {
      const current = read(WISHLIST_KEY);
      write(
        WISHLIST_KEY,
        current.includes(slug) ? current.filter((item) => item !== slug) : [...current, slug],
      );
    },
  },
};
