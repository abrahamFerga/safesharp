#![allow(unused, non_snake_case)]
struct List { Items: std::boxed::Box<[i32]> }
fn Steal(list: &mut List) -> std::boxed::Box<[i32]> { let items = list.Items; return items; }
fn main() {
    let mut list = List { Items: vec![0; 2].into_boxed_slice() };
    std::process::exit(Steal(&mut list).len() as i32);
}
