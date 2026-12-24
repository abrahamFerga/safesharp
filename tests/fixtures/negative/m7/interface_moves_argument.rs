#![allow(unused, non_snake_case)]
trait IKeeper<T> { fn Keep(&mut self, item: T); }
fn Twice<T, K: IKeeper<T>>(item: T, keeper: &mut K) { keeper.Keep(item); keeper.Keep(item); }
fn main() {}
