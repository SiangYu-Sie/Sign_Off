import { test } from "node:test";
import assert from "node:assert/strict";
import { ApprovalOperationStore } from "../src/ApprovalFlow.Web/ClientApp/src/approval-operations.js";

class MemoryStorage {
  data = new Map();
  get length() { return this.data.size; }
  key(index) { return [...this.data.keys()][index]; }
  getItem(key) { return this.data.get(key) ?? null; }
  setItem(key, value) { this.data.set(key, value); }
  removeItem(key) { this.data.delete(key); }
}

test("uncertain operation survives reopening, retains original content and isolates users", () => {
  const storage = new MemoryStorage();
  const first = new ApprovalOperationStore(storage).begin("actor", "task", "approve", { comment: "original" }, "version");
  const reopened = new ApprovalOperationStore(storage);
  const retry = reopened.begin("actor", "task", "reject", { comment: "changed" }, "changed");
  assert.deepEqual(retry, first);
  assert.equal(reopened.read("other-user", "task"), null);
  assert.equal(reopened.list("actor").length, 1);
  assert.equal(reopened.list("other-user").length, 0);
  reopened.complete("actor", "task");
  assert.equal(reopened.read("actor", "task"), null);
  assert.notEqual(reopened.begin("actor", "task", "approve", {}, "version").key, first.key);
});

test("storage failure cannot produce an unrecorded command", () => {
  const storage = new MemoryStorage();
  storage.setItem = () => { throw new Error("storage blocked"); };
  assert.throws(() => new ApprovalOperationStore(storage).begin("actor", "task", "approve", {}, "version"));
});
