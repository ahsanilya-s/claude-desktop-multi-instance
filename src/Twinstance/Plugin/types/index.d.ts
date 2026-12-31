/** A conversation in the panel. Its title is empty while this account may not read it. */
export type Item = { code: string; title: string; who: string; when: string; may: boolean; detail: string }
export type Task = { number: number; text: string; taken: boolean; mine: boolean; by: string }
/** The newest work of another account in this folder. */
export type Other = { code: string; who: string; when: string; minutes: number }
/** `moreItems` and `moreTasks` say how many there are besides those in the lists. */
export type Panel = {
  project: string
  me: string
  items: Item[]
  moreItems?: number
  tasks: Task[]
  moreTasks?: number
  readers: string[]
  other: Other | null
}

declare module 'claude-code' {
  interface PluginState {
    twinstance: { panel: Shaped<Panel | null>; note: string; isHidden: boolean; isOld: boolean }
  }
}
