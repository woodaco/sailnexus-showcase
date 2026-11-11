/** A single entry in the model-type routing chain */
export interface ModelTypeRouteDto {
	id: number;
	modelType: string;
	targetType: 'LocalServer' | 'CloudProvider';
	serverId?: number;
	serverName?: string;
	serverUrl?: string;
	serverHealthStatus?: string;
	serverIsEnabled?: boolean;
	providerId?: number;
	providerName?: string;
	providerType?: string;
	providerIsEnabled?: boolean;
	priority: number;
	isEnabled: boolean;
	modelId?: string;
}

/** Entry for updating routes (sent to backend) */
export interface ModelTypeRouteEntry {
	targetType: 'LocalServer' | 'CloudProvider';
	serverId?: number;
	providerId?: number;
	isEnabled: boolean;
	modelId: string;
}

/** Request body for PUT /api/modeltyperoute/{modelType} */
export interface UpdateModelTypeRoutesRequest {
	routes: ModelTypeRouteEntry[];
}
