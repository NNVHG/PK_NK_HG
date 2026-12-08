export interface RequestToken {
  readonly id: number;
  readonly owner: string;
}

export interface LatestRequestGuard {
  next(): RequestToken;
  snapshot(): RequestToken;
  isCurrent(token: RequestToken): boolean;
  isSameGeneration(token: RequestToken): boolean;
  isSameOwner(token: RequestToken): boolean;
  isDisposed(): boolean;
  invalidate(): void;
  dispose(): void;
}

export function buildActorKey(
  userId: number | string | null | undefined,
  role: string | null | undefined
): string {
  return `${userId}/${role}`;
}

export function useLatestRequest(getOwner: () => string = () => ''): LatestRequestGuard {
  let generation = 0;
  let disposed = false;

  return {
    next() {
      generation += 1;
      return { id: generation, owner: getOwner() };
    },
    snapshot() {
      return { id: generation, owner: getOwner() };
    },
    isCurrent(token) {
      return !disposed && token.id === generation && token.owner === getOwner();
    },
    isSameGeneration(token) {
      return !disposed && token.id === generation;
    },
    isSameOwner(token) {
      return !disposed && token.owner === getOwner();
    },
    isDisposed() {
      return disposed;
    },
    invalidate() {
      generation += 1;
    },
    dispose() {
      disposed = true;
      generation += 1;
    }
  };
}
