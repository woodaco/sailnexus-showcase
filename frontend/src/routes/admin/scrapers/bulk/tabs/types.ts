export type BulkActionType = 'start' | 'stop' | 'restart' | 'enable' | 'disable' | 'delete' | '';

export interface BulkOperationResult {
  scraperId: number;
  scraperName: string;
  action: string;
  success: boolean;
  message: string;
}
