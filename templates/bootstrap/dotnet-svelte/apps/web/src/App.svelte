<script lang="ts">
  import NewOrderScreen from "./screens/NewOrderScreen.svelte";
  import OrdersScreen from "./screens/OrdersScreen.svelte";

  function currentPath(): string {
    return typeof window === "undefined" ? "/" : window.location.pathname;
  }

  let pathname = $state(currentPath());

  function navigate(to: string): void {
    if (typeof window !== "undefined" && window.location.pathname !== to) {
      window.history.pushState(null, "", to);
    }
    pathname = to;
  }

  function handlePopState(): void {
    pathname = currentPath();
  }
</script>

<svelte:window onpopstate={handlePopState} />

<header>
  <a
    href="/"
    onclick={(event) => {
      event.preventDefault();
      navigate("/");
    }}
  >
    __PROJECT__
  </a>
  <nav aria-label="Primary">
    <a
      href="/"
      onclick={(event) => {
        event.preventDefault();
        navigate("/");
      }}
    >
      Orders
    </a>
    <a
      href="/new"
      onclick={(event) => {
        event.preventDefault();
        navigate("/new");
      }}
    >
      New Order
    </a>
  </nav>
</header>

<main>
  {#if pathname === "/new"}
    <NewOrderScreen onNavigate={navigate} />
  {:else}
    <OrdersScreen onNavigate={navigate} />
  {/if}
</main>
