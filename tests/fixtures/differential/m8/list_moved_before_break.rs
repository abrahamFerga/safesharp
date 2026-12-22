#![allow(unused, non_snake_case)]
fn Run() -> i32 {
    let list = vec![1, 2];
    let mut other = Vec::new();
    for item in &list {
        other = list;
        break;
    }
    return other.len() as i32;
}
fn main() { std::process::exit(Run()); }
