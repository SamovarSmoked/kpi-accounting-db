import { useCallback, useEffect, useState } from "react";
import type { AppRoute } from "../types/kpi";

const ROUTE_PATHS: Record<AppRoute, string> = {
  kiosk: "/kiosk",
  supervisor: "/supervisor",
  admin: "/admin",
  tv: "/tv"
};

function parseRouteFromLocation(): AppRoute {
  const path = window.location.pathname.toLowerCase();
  if (path.startsWith("/supervisor")) {
    return "supervisor";
  }
  if (path.startsWith("/admin")) {
    return "admin";
  }
  if (path.startsWith("/tv") || path.startsWith("/board")) {
    return "tv";
  }
  return "kiosk";
}

export function useAppRoute() {
  const [route, setRoute] = useState<AppRoute>(() => {
    const resolved = parseRouteFromLocation();
    if (window.location.pathname === "/") {
      window.history.replaceState(null, "", ROUTE_PATHS.kiosk);
    }
    return resolved;
  });

  useEffect(() => {
    const handlePopState = () => {
      setRoute(parseRouteFromLocation());
    };
    window.addEventListener("popstate", handlePopState);
    return () => window.removeEventListener("popstate", handlePopState);
  }, []);

  const navigate = useCallback((nextRoute: AppRoute) => {
    const targetPath = ROUTE_PATHS[nextRoute];
    if (window.location.pathname !== targetPath) {
      window.history.pushState(null, "", targetPath);
    }
    setRoute(nextRoute);
  }, []);

  return { route, navigate };
}
