export class ApprovalOperationStore {
  constructor(storage) { this.storage = storage; }

  storageKey(actorId, taskId) { return `approvalflow:approval:${actorId}:${taskId}`; }

  read(actorId, taskId) {
    const raw = this.storage.getItem(this.storageKey(actorId, taskId));
    if (raw === null) return null;
    const value = JSON.parse(raw);
    if (value.actorId !== actorId || value.taskId !== taskId
        || !["approve", "return", "reject", "delegate"].includes(value.action)
        || typeof value.key !== "string" || typeof value.bodyJson !== "string"
        || typeof value.rowVersion !== "string")
      throw new Error("尚未確認的操作資料無法讀取，請先確認案件處理結果。");
    JSON.parse(value.bodyJson);
    return value;
  }

  begin(actorId, taskId, action, body, rowVersion) {
    const existing = this.read(actorId, taskId);
    if (existing) return existing;
    const operation = { actorId, taskId, action, bodyJson: JSON.stringify(body), rowVersion,
      key: `${action}-${crypto.randomUUID()}` };
    // Persist before sending; storage failure must prevent a request without recoverable retry data.
    this.storage.setItem(this.storageKey(actorId, taskId), JSON.stringify(operation));
    return operation;
  }

  list(actorId) {
    const prefix = `approvalflow:approval:${actorId}:`;
    const result = [];
    for (let index = 0; index < this.storage.length; index++) {
      const key = this.storage.key(index);
      if (key?.startsWith(prefix)) result.push(this.read(actorId, key.slice(prefix.length)));
    }
    return result;
  }

  complete(actorId, taskId) { this.storage.removeItem(this.storageKey(actorId, taskId)); }
}
