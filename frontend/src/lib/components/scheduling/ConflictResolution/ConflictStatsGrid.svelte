<script lang="ts">
    import { AlertCircle, AlertTriangle, CheckCircle2, XCircle } from '@lucide/svelte';
    import { Card, CardContent } from '$lib/components/ui/card';

    interface Props {
        total: number;
        unresolved: number;
        critical: number;
        autoResolvable: number;
    }

    let { total, unresolved, critical, autoResolvable }: Props = $props();
</script>

<div class="grid grid-cols-2 md:grid-cols-4 gap-4">
    <Card class="bg-gradient-to-br from-slate-800/80 to-orange-900/80 border-orange-500/30">
        <CardContent class="p-4">
            <div class="flex items-center space-x-3">
                <div class="p-2 bg-gradient-to-br from-orange-600 to-orange-700 rounded-lg">
                    <AlertTriangle class="w-5 h-5 text-white" />
                </div>
                <div>
                    <p class="text-2xl font-bold text-white">{total}</p>
                    <p class="text-sm text-orange-300 font-mono">Total Conflicts</p>
                </div>
            </div>
        </CardContent>
    </Card>

    <Card class="bg-gradient-to-br from-slate-800/80 to-red-900/80 border-red-500/30">
        <CardContent class="p-4">
            <div class="flex items-center space-x-3">
                <div class="p-2 bg-gradient-to-br from-red-600 to-red-700 rounded-lg">
                    <XCircle class="w-5 h-5 text-white" />
                </div>
                <div>
                    <p class="text-2xl font-bold text-white">{unresolved}</p>
                    <p class="text-sm text-red-300 font-mono">Unresolved</p>
                </div>
            </div>
        </CardContent>
    </Card>

    <Card class="bg-gradient-to-br from-slate-800/80 to-red-900/80 border-red-500/30">
        <CardContent class="p-4">
            <div class="flex items-center space-x-3">
                <div class="p-2 bg-gradient-to-br from-red-600 to-red-700 rounded-lg animate-pulse">
                    <AlertCircle class="w-5 h-5 text-white" />
                </div>
                <div>
                    <p class="text-2xl font-bold text-white">{critical}</p>
                    <p class="text-sm text-red-300 font-mono">Critical</p>
                </div>
            </div>
        </CardContent>
    </Card>

    <Card class="bg-gradient-to-br from-slate-800/80 to-green-900/80 border-green-500/30">
        <CardContent class="p-4">
            <div class="flex items-center space-x-3">
                <div class="p-2 bg-gradient-to-br from-green-600 to-green-700 rounded-lg">
                    <CheckCircle2 class="w-5 h-5 text-white" />
                </div>
                <div>
                    <p class="text-2xl font-bold text-white">{autoResolvable}</p>
                    <p class="text-sm text-green-300 font-mono">Auto-Resolvable</p>
                </div>
            </div>
        </CardContent>
    </Card>
</div>
