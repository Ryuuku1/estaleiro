import { createRootRoute, createRoute, createRouter } from '@tanstack/react-router'
import { RootLayout } from './components/RootLayout'
import { requireAuth } from './features/auth/guard'
import { LoginPage } from './features/auth/LoginPage'
import { DashboardPage } from './features/dashboard/DashboardPage'
import { PlanPage } from './features/plan/PlanPage'
import { TendersPage } from './features/tenders/TendersPage'
import { TenderWorkspacePage } from './features/workspace/TenderWorkspacePage'

const rootRoute = createRootRoute({
  component: RootLayout,
})

const indexRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/',
  beforeLoad: requireAuth,
  component: DashboardPage,
})

const loginRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/login',
  component: LoginPage,
})

const planRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/plan',
  beforeLoad: requireAuth,
  component: PlanPage,
})

const tendersRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/tenders',
  beforeLoad: requireAuth,
  component: TendersPage,
})

const tenderWorkspaceRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/tenders/$tenderId',
  beforeLoad: requireAuth,
  component: TenderWorkspacePage,
})

const routeTree = rootRoute.addChildren([
  indexRoute,
  loginRoute,
  planRoute,
  tendersRoute,
  tenderWorkspaceRoute,
])

export const router = createRouter({ routeTree })

declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router
  }
}
