#![allow(unused, non_snake_case)]
struct Box { Value: i32 }
fn main() {
    let mut a = Box { Value: 0 };
    let r = &mut a;
    let q = &mut r.Value;
    r.Value = 2;
    *q = 1;
    std::process::exit(a.Value);
}
