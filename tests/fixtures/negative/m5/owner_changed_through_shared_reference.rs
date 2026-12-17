#![allow(unused, non_snake_case)]
struct Box { Value: i32 }
fn Change(b: &Box) { b.Value = 1; }
fn main() {
    let a = Box { Value: 0 };
    Change(&a);
    std::process::exit(a.Value);
}
