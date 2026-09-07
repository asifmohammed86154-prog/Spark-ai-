"use client";

import { useCallback, useEffect, useState } from "react";
import { localVault } from "@/lib/localVault";

export function useVault() {
  const [cart, setCart] = useState<string[]>([]);
  const [wishlist, setWishlist] = useState<string[]>([]);

  const refresh = useCallback(() => {
    setCart(localVault.cart.list());
    setWishlist(localVault.wishlist.list());
  }, []);

  useEffect(() => {
    refresh();
    window.addEventListener("storage", refresh);
    window.addEventListener("infinity-vault", refresh);
    return () => {
      window.removeEventListener("storage", refresh);
      window.removeEventListener("infinity-vault", refresh);
    };
  }, [refresh]);

  const emit = () => window.dispatchEvent(new Event("infinity-vault"));

  return {
    cart,
    wishlist,
    cartCount: cart.length,
    wishlistCount: wishlist.length,
    inCart: (slug: string) => cart.includes(slug),
    wished: (slug: string) => wishlist.includes(slug),
    addToCart: (slug: string) => {
      localVault.cart.add(slug);
      emit();
      refresh();
    },
    removeFromCart: (slug: string) => {
      localVault.cart.remove(slug);
      emit();
      refresh();
    },
    toggleWishlist: (slug: string) => {
      localVault.wishlist.toggle(slug);
      emit();
      refresh();
    },
  };
}
