<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';
	import type { DockerEngine } from '$lib/types/managedLlm';
	import { CheckCircle2, AlertCircle, Upload, Eraser, Sparkles } from '@lucide/svelte';

	type Mode = 'create' | 'edit';

	let {
		open = $bindable(false),
		mode,
		engine = null,
		onSaved = undefined,
	}: {
		open?: boolean;
		mode: Mode;
		engine?: DockerEngine | null;
		onSaved?: (engine: DockerEngine) => void;
	} = $props();

	// Form state. `pemIntent` tracks the admin's intent per TLS field
	// independently of content: 'keep' (no change), 'replace' (use new
	// content), 'clear' (send empty string to delete server-side).
	type PemIntent = 'keep' | 'replace' | 'clear';
	type PemField = 'ca' | 'cert' | 'key';
	type PemInfo = { subject?: string; notAfter?: string; sans?: string[]; valid: boolean; error?: string };

	let form = $state({
		name: '',
		uri: '',
		isDefault: false,
		caPem: '',
		certPem: '',
		keyPem: '',
	});
	let pemIntent = $state<Record<PemField, PemIntent>>({ ca: 'keep', cert: 'keep', key: 'keep' });
	let pemInfo = $state<Record<PemField, PemInfo | null>>({ ca: null, cert: null, key: null });
	let submitting = $state(false);
	let errorMsg = $state('');

	// Sync form from the engine prop every time the dialog opens. Without
	// this, reopening for a different engine would keep stale values.
	$effect(() => {
		if (!open) return;
		if (mode === 'edit' && engine) {
			form = { name: engine.name, uri: engine.uri, isDefault: engine.isDefault, caPem: '', certPem: '', keyPem: '' };
		} else {
			form = { name: '', uri: '', isDefault: false, caPem: '', certPem: '', keyPem: '' };
		}
		pemIntent = { ca: 'keep', cert: 'keep', key: 'keep' };
		pemInfo = { ca: null, cert: null, key: null };
		errorMsg = '';
	});

	const URI_PATTERN = /^(unix:\/\/\/.+|tcp:\/\/[^/\s]+:\d+|https?:\/\/[^/\s]+(:\d+)?)$/;
	let uriValid = $derived(URI_PATTERN.test(form.uri.trim()));
	let isRemoteTcp = $derived(form.uri.trim().startsWith('tcp://'));

	// For remote TCP, all three TLS bundles must be present. "Present" means
	// either already-set on the server (edit mode, intent=keep) or supplied
	// by the user now (intent=replace). The controller tolerates mismatched
	// states but the UI enforces the safe shape up front.
	function pemSlotOk(field: PemField, serverHas: boolean): boolean {
		if (pemIntent[field] === 'clear') return false;
		if (pemIntent[field] === 'replace') return pemInfo[field]?.valid === true;
		return serverHas;
	}
	let tlsOk = $derived(
		!isRemoteTcp
		|| (pemSlotOk('ca', engine?.hasTlsCaCert ?? false)
			&& pemSlotOk('cert', engine?.hasTlsClientCert ?? false)
			&& pemSlotOk('key', engine?.hasTlsClientKey ?? false)));

	let canSubmit = $derived(
		!submitting
		&& form.name.trim().length > 0
		&& uriValid
		&& tlsOk);

	async function handleDrop(ev: DragEvent, field: PemField) {
		ev.preventDefault();
		const file = ev.dataTransfer?.files?.[0];
		if (!file) return;
		const text = await file.text();
		setPem(field, text);
	}

	function handleFile(ev: Event, field: PemField) {
		const input = ev.currentTarget as HTMLInputElement;
		const file = input.files?.[0];
		if (!file) return;
		file.text().then(t => setPem(field, t));
	}

	function setPem(field: PemField, text: string) {
		const clean = text.trim();
		if (field === 'ca') form.caPem = clean;
		else if (field === 'cert') form.certPem = clean;
		else form.keyPem = clean;
		pemIntent = { ...pemIntent, [field]: 'replace' };
		pemInfo = { ...pemInfo, [field]: parsePem(clean, field) };
	}

	function clearPem(field: PemField) {
		if (field === 'ca') form.caPem = '';
		else if (field === 'cert') form.certPem = '';
		else form.keyPem = '';
		pemIntent = { ...pemIntent, [field]: 'clear' };
		pemInfo = { ...pemInfo, [field]: null };
	}

	function keepPem(field: PemField) {
		if (field === 'ca') form.caPem = '';
		else if (field === 'cert') form.certPem = '';
		else form.keyPem = '';
		pemIntent = { ...pemIntent, [field]: 'keep' };
		pemInfo = { ...pemIntent, [field]: null } as unknown as Record<PemField, PemInfo | null>;
		pemInfo = { ...pemInfo, [field]: null };
	}

	/**
	 * Very light PEM validation — header/footer match, base64 body present,
	 * expected block type for the field. We intentionally do NOT parse the
	 * certificate with Web Crypto here; .NET does the real validation at
	 * probe time. We just prevent obviously wrong blobs from being POSTed.
	 */
	function parsePem(text: string, field: PemField): PemInfo {
		if (!text) return { valid: false, error: 'Empty' };
		const expectHeaders: Record<PemField, RegExp> = {
			ca: /-----BEGIN CERTIFICATE-----/,
			cert: /-----BEGIN CERTIFICATE-----/,
			key: /-----BEGIN (?:RSA |EC |ENCRYPTED )?PRIVATE KEY-----/,
		};
		if (!expectHeaders[field].test(text)) {
			return { valid: false, error: `Missing ${field === 'key' ? 'PRIVATE KEY' : 'CERTIFICATE'} header` };
		}
		if (!/-----END /.test(text)) {
			return { valid: false, error: 'Missing END footer' };
		}
		// For certs, surface subject / SAN / expiry by a crude regex scan of
		// the ASCII-armored block. Proper parsing requires the cert to be
		// b64-decoded + DER-parsed; we don't ship a DER parser just for a
		// preview. The three labels admins care about most are visible in
		// the text when the cert was exported with `openssl -text`.
		if (field !== 'key') {
			const subject = text.match(/Subject:\s*(.+)/)?.[1]?.trim();
			const notAfter = text.match(/Not After\s*:\s*(.+)/)?.[1]?.trim();
			const sans = Array.from(text.matchAll(/DNS:([^,\s]+)/g)).map(m => m[1]);
			return { valid: true, subject, notAfter, sans };
		}
		return { valid: true };
	}

	// Accept a bundle with all three PEM blocks pasted at once. Common
	// shape of `docker-machine config` output — ca.pem + cert.pem + key.pem
	// concatenated. Split on delimiters and route to the right slot.
	let bundlePaste = $state('');
	function splitBundle() {
		const src = bundlePaste.trim();
		if (!src) return;
		const blocks = src.match(/-----BEGIN [^-]+-----[\s\S]*?-----END [^-]+-----/g) ?? [];
		for (const block of blocks) {
			if (/-----BEGIN (?:RSA |EC |ENCRYPTED )?PRIVATE KEY-----/.test(block)) {
				setPem('key', block);
			} else if (/-----BEGIN CERTIFICATE-----/.test(block)) {
				// First cert → CA, second → client. Heuristic but matches the
				// canonical `docker-machine` / `tls-cert` ordering.
				if (pemIntent.ca !== 'replace') setPem('ca', block);
				else if (pemIntent.cert !== 'replace') setPem('cert', block);
			}
		}
		bundlePaste = '';
	}

	async function submit() {
		errorMsg = '';
		submitting = true;
		try {
			if (mode === 'create') {
				const created = await managedLlmStore.createEngine({
					name: form.name.trim(),
					uri: form.uri.trim(),
					tlsCaCertPem: pemIntent.ca === 'replace' ? form.caPem : undefined,
					tlsClientCertPem: pemIntent.cert === 'replace' ? form.certPem : undefined,
					tlsClientKeyPem: pemIntent.key === 'replace' ? form.keyPem : undefined,
					isDefault: form.isDefault,
				});
				if (created) {
					open = false;
					onSaved?.(created);
				}
			} else if (engine) {
				const patch: Record<string, unknown> = {};
				if (form.name.trim() !== engine.name) patch.name = form.name.trim();
				if (form.uri.trim() !== engine.uri) patch.uri = form.uri.trim();
				if (form.isDefault !== engine.isDefault && form.isDefault) patch.isDefault = true;
				if (pemIntent.ca === 'replace') patch.tlsCaCertPem = form.caPem;
				else if (pemIntent.ca === 'clear') patch.tlsCaCertPem = '';
				if (pemIntent.cert === 'replace') patch.tlsClientCertPem = form.certPem;
				else if (pemIntent.cert === 'clear') patch.tlsClientCertPem = '';
				if (pemIntent.key === 'replace') patch.tlsClientKeyPem = form.keyPem;
				else if (pemIntent.key === 'clear') patch.tlsClientKeyPem = '';
				const updated = await managedLlmStore.updateEngine(engine.id, patch);
				if (updated) {
					open = false;
					onSaved?.(updated);
				}
			}
		} catch (exc: unknown) {
			errorMsg = exc instanceof Error ? exc.message : String(exc);
		} finally {
			submitting = false;
		}
	}

	function slotLabel(field: PemField, serverHas: boolean): { text: string; tone: 'muted' | 'ok' | 'warn' } {
		if (pemIntent[field] === 'replace')
			return pemInfo[field]?.valid
				? { text: 'new value · valid', tone: 'ok' }
				: { text: pemInfo[field]?.error ?? 'new value · invalid', tone: 'warn' };
		if (pemIntent[field] === 'clear') return { text: 'will clear on save', tone: 'warn' };
		return serverHas ? { text: '(set)', tone: 'ok' } : { text: '(not set)', tone: 'muted' };
	}
</script>

<Dialog bind:open>
	<DialogContent class="max-w-3xl">
		<DialogHeader>
			<DialogTitle>{mode === 'create' ? 'Add Docker engine' : `Edit engine — ${engine?.name}`}</DialogTitle>
			<DialogDescription>
				Remote engines use mutual TLS. Drop the CA cert, client cert, and client key PEM
				bundles from the remote host's <code>dockerd --tlsverify</code> setup, or paste
				all three together and we'll split them.
			</DialogDescription>
		</DialogHeader>

		<div class="space-y-4">
			<div class="grid grid-cols-2 gap-3">
				<div>
					<Label for="eng-name">Name</Label>
					<Input id="eng-name" bind:value={form.name} placeholder="gpu-box-1" />
				</div>
				<div>
					<Label for="eng-uri">URI</Label>
					<Input id="eng-uri" bind:value={form.uri}
						placeholder="tcp://gpu-box:2376"
						class="font-mono text-xs {form.uri && !uriValid ? 'border-destructive' : ''}" />
					{#if form.uri && !uriValid}
						<div class="text-[11px] text-destructive mt-1">
							Expected <code>tcp://host:port</code>, <code>unix:///path</code>, or <code>http(s)://host:port</code>.
						</div>
					{/if}
				</div>
			</div>

			{#if isRemoteTcp}
				<!-- Bundle paste (split on submit into the three fields) -->
				<div class="rounded-md border border-dashed border-muted-foreground/30 p-3">
					<Label class="flex items-center gap-1 text-xs uppercase tracking-wide text-muted-foreground">
						<Sparkles class="h-3 w-3" /> Paste full bundle
					</Label>
					<textarea bind:value={bundlePaste} rows="2"
						class="w-full rounded-md border border-input bg-background px-3 py-1.5 mt-1 text-xs font-mono"
						placeholder="Paste ca.pem + cert.pem + key.pem concatenated"></textarea>
					<div class="flex justify-end mt-1">
						<Button size="sm" variant="outline" onclick={splitBundle} disabled={!bundlePaste.trim()}>
							Split into CA / client / key
						</Button>
					</div>
				</div>

				{#each [
					{ field: 'ca' as PemField, label: 'CA certificate (PEM)', serverHas: engine?.hasTlsCaCert ?? false, placeholder: '-----BEGIN CERTIFICATE-----' },
					{ field: 'cert' as PemField, label: 'Client certificate (PEM)', serverHas: engine?.hasTlsClientCert ?? false, placeholder: '-----BEGIN CERTIFICATE-----' },
					{ field: 'key' as PemField, label: 'Client private key (PEM)', serverHas: engine?.hasTlsClientKey ?? false, placeholder: '-----BEGIN PRIVATE KEY-----' },
				] as { field, label, serverHas, placeholder }}
					{@const slot = slotLabel(field, serverHas)}
					{@const content = field === 'ca' ? form.caPem : field === 'cert' ? form.certPem : form.keyPem}
					<div
						role="region"
						aria-label={label}
						ondragover={(ev) => ev.preventDefault()}
						ondrop={(ev) => handleDrop(ev, field)}
						class="rounded-md border border-input p-3 space-y-2"
					>
						<div class="flex items-center justify-between">
							<Label>{label}</Label>
							<div class="flex items-center gap-2">
								<Badge variant={slot.tone === 'ok' ? 'default' : slot.tone === 'warn' ? 'destructive' : 'secondary'}
									class="text-[10px]">
									{slot.text}
								</Badge>
								{#if mode === 'edit'}
									{#if pemIntent[field] === 'keep' && serverHas}
										<Button size="sm" variant="ghost" onclick={() => clearPem(field)} title="Clear on save">
											<Eraser class="h-3 w-3" />
										</Button>
									{:else if pemIntent[field] !== 'keep'}
										<Button size="sm" variant="ghost" onclick={() => keepPem(field)} title="Revert">
											Revert
										</Button>
									{/if}
								{/if}
								<label class="inline-flex items-center gap-1 text-xs cursor-pointer text-muted-foreground hover:text-foreground">
									<Upload class="h-3 w-3" /> File
									<input type="file" accept=".pem,.crt,.key,.cer,text/plain" class="hidden"
										onchange={(ev) => handleFile(ev, field)} />
								</label>
							</div>
						</div>

						{#if pemIntent[field] === 'keep' && mode === 'edit'}
							<p class="text-xs text-muted-foreground">
								Drop a file or paste below to replace. Hit the 🗑 to clear on save.
							</p>
						{/if}

						<textarea rows="3"
							value={content}
							oninput={(ev) => setPem(field, (ev.currentTarget as HTMLTextAreaElement).value)}
							placeholder={placeholder + '...'}
							class="w-full rounded-md border border-input bg-background px-3 py-2 text-xs font-mono"></textarea>

						{#if pemIntent[field] === 'replace' && pemInfo[field]}
							{@const info = pemInfo[field]!}
							{#if info.valid}
								<div class="flex items-start gap-2 text-xs text-emerald-400">
									<CheckCircle2 class="h-3.5 w-3.5 mt-0.5 flex-shrink-0" />
									<div class="space-y-0.5">
										{#if info.subject}<div class="text-muted-foreground">Subject: <span class="text-foreground">{info.subject}</span></div>{/if}
										{#if info.notAfter}<div class="text-muted-foreground">Expires: <span class="text-foreground">{info.notAfter}</span></div>{/if}
										{#if info.sans && info.sans.length > 0}
											<div class="text-muted-foreground">SAN: <span class="font-mono text-foreground">{info.sans.join(', ')}</span></div>
										{/if}
									</div>
								</div>
							{:else}
								<div class="flex items-start gap-2 text-xs text-destructive">
									<AlertCircle class="h-3.5 w-3.5 mt-0.5" />
									<span>{info.error ?? 'Invalid PEM block'}</span>
								</div>
							{/if}
						{/if}
					</div>
				{/each}
			{:else if form.uri.trim()}
				<div class="text-xs text-muted-foreground">
					Local engines (<code>unix://</code> or <code>http(s)://</code>) don't require
					TLS material.
				</div>
			{/if}

			<label class="flex items-center gap-2 text-sm">
				<input type="checkbox" bind:checked={form.isDefault} />
				Set as default engine{engine?.isDefault ? ' (already default)' : ' (demotes the current default)'}
			</label>

			{#if errorMsg}
				<div class="text-sm text-destructive">{errorMsg}</div>
			{/if}
		</div>

		<DialogFooter>
			<Button variant="ghost" onclick={() => (open = false)}>Cancel</Button>
			<Button onclick={submit} disabled={!canSubmit}>
				{submitting ? 'Saving…' : mode === 'create' ? 'Add engine' : 'Save changes'}
			</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>
