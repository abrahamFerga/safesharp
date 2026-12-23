#![allow(unused, non_snake_case)]
fn Replace(list: &mut Box<Vec<i32>>) -> i32 { *list = Box::new(vec![1]); 2 }
fn Run() -> i32 {
    let mut list = Box::new(vec![7, 8, 9]);
    let l = &mut *list;
    let v = Replace(&mut list);
    l[1] = v;
    return list[0];
}
fn main() { std::process::exit(Run()); }
