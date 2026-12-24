#![allow(unused, non_snake_case)]
trait IShape { fn Area(&self) -> i32; }
struct Square { calls: i32 }
impl IShape for Square { fn Area(&self) -> i32 { self.calls += 1; self.calls } }
fn main() {}
