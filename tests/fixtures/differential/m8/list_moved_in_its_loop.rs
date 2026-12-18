#![allow(unused, non_snake_case)]
fn main() {
    let list = vec![1, 2];
    for item in &list {
        let other = list;
        break;
    }
}
