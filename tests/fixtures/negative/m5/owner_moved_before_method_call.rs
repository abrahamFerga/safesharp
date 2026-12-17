#![allow(unused, non_snake_case)]
struct Box { Value: i32 }
impl Box { fn Read(&self) -> i32 { self.Value } }
fn Take(b: Box) -> i32 { b.Value }
fn main() {
    let a = Box { Value: 0 };
    let n = Take(a);
    std::process::exit(n + a.Read());
}
