<!--
  /subscription redirects to /pricing via the universal `load()` in
  +page.ts. The prerendered output is a 302 HTML response, so this
  template only renders if a future change removes the redirect — it
  serves as a graceful fallback rather than the primary path.
-->
<div class="flex flex-col items-center justify-center h-full">
  <p class="text-muted-foreground">Redirecting to pricing&hellip;</p>
</div>
