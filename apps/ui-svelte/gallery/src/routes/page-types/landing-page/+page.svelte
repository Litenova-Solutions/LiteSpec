<script lang="ts">
  // The gallery landing page: the LandingPage page type with the library
  // catalogue start page and one primary call to action per entry point.
  import { LandingPage } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Landing page</h1>
  <p class="text-sm text-muted-foreground">
    The library catalogue start page with one primary call to action per entry point.
  </p>
  <LandingPage
    title="Library catalogue"
    description="Find books, follow loans, and keep reading lists."
    entryPoints={[
      {
        key: "search",
        title: "Search the catalogue",
        description: "Find a book by title, author, or subject.",
        command: { label: "Search books", href: "#catalogue-search", tone: "primary" },
      },
      {
        key: "loans",
        title: "Your loans",
        description: "See due dates and renew borrowed books.",
        command: { label: "Open your loans", href: "#loans", tone: "primary" },
      },
      {
        key: "lists",
        title: "Reading lists",
        description: "Follow the lists the librarians keep.",
        command: { label: "Open reading lists", href: "#reading-lists", tone: "primary" },
      },
    ]}
    state="ready"
    errorText="The catalogue start page failed to load."
  />
</div>
