/** Permissions of the credentials of an MCP client. Every credential can read; editing the planning is opt-in */
export const MCP_READ_SCOPE = 'mcp:read';
export const TRAINING_WRITE_SCOPE = 'training:write';

export const canEditTraining = (scopes: string[]) => scopes.includes(TRAINING_WRITE_SCOPE);
