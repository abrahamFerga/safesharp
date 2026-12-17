#![allow(unused, non_snake_case)]
struct Box { Value: i32 }
fn main() {
    let mut a = Box { Value: 0 };
    let r = &mut a.Value;
    a = Box { Value: 0 };
    *r = 1;
    std::process::exit(a.Value);
}
