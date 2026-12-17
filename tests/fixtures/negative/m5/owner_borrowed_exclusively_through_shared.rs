#![allow(unused, non_snake_case)]
struct Box { Value: i32 }
fn Bump(value: &mut i32) { *value += 1; }
fn Change(b: &Box) { Bump(&mut b.Value); }
fn main() {
    let a = Box { Value: 0 };
    Change(&a);
    std::process::exit(a.Value);
}
